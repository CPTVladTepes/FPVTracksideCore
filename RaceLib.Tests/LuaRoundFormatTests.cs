using System.Linq;
using Xunit;

namespace RaceLib.Tests
{
    /// <summary>
    /// Rounds built by <see cref="RaceLib.Format.LuaRoundFormat"/> when pilots sit out a round of the stage.
    /// </summary>
    public class LuaRoundFormatTests
    {
        private const string ScriptName = "sit_out.lua";

        // Everyone flies rounds 1 and 3, the first four pilots fly round 2.
        private const string Script = @"
            function generate(round, pilots, channels, options)
                if round.stage_index == 2 then
                    return { { pilots[1].id, pilots[2].id, pilots[3].id, pilots[4].id } }
                end

                local everyone = round.stage_index == 1 and pilots or get_pilots_in_round(-2)
                local races = { {}, {} }
                for i, p in ipairs(everyone) do
                    if round.stage_index == 1 or #get_results(p.id) > 0 then
                        table.insert(races[i <= 4 and 1 or 2], p.id)
                    end
                end
                round.event_type = 'Race'
                return races
            end";

        private static readonly string[] Everyone = { "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8" };

        [Fact]
        public void PilotsWhoSatOutTheLastRoundCanFlyAgain()
        {
            using (ScriptedEvent ev = new ScriptedEvent(8, 4))
            {
                FlyTwoRounds(ev);

                Assert.Equal(Everyone, ev.Races(3).SelectMany(r => r).OrderBy(n => n));
            }
        }

        [Fact]
        public void PilotsWhoSatOutTheLastRoundKeepTheirChannel()
        {
            Channel[] channels = Channel.RaceBand.Take(4).Reverse().ToArray();
            using (ScriptedEvent ev = new ScriptedEvent(8, channels))
            {
                FlyTwoRounds(ev);

                Race before = ev.GetRaces(1)[1];
                Race after = ev.GetRaces(3)[1];
                Assert.Equal(4, after.Pilots.Length);
                Assert.All(after.Pilots, p => Assert.Equal(before.GetChannel(p), after.GetChannel(p)));
            }
        }

        [Fact]
        public void TheRoundKeepsItsNameWhenTheEventIsReopened()
        {
            using (ScriptedEvent ev = new ScriptedEvent(4, 4))
            {
                ev.AddScript(ScriptName, @"
                    function generate(round, pilots, channels, options)
                        round.name = 'Semi Final ' .. round.stage_index
                        round.event_type = 'Race'
                        return { { pilots[1].id, pilots[2].id } }
                    end");
                ev.StartStage(ScriptName);
                ev.FlyRound(1, "P1", "P2");
                ev.Reopen();

                Assert.Equal(new[] { "Semi Final 1", "Semi Final 2" }, ev.Rounds.Select(r => r.Name));
            }
        }

        [Fact]
        public void APilotReplacedInAFullRaceLeavesTheirChannel()
        {
            using (ScriptedEvent ev = new ScriptedEvent(5, 4))
            {
                // P1 only flies round 2 if they win round 1, P5 takes their place otherwise.
                ev.AddScript(ScriptName, @"
                    function generate(round, pilots, channels, options)
                        round.event_type = 'Race'
                        local ids = map(pilots, function(p) return p.id end)
                        if round.stage_index == 1 then
                            return { { ids[1], ids[2], ids[3], ids[4] }, { ids[5] } }
                        end

                        local out = 'P5'
                        for _, p in ipairs(pilots) do
                            if p.name == 'P1' and get_position(p.id) ~= 1 then out = 'P1' end
                        end
                        local racers = filter(pilots, function(p) return p.name ~= out end)
                        return { map(racers, function(p) return p.id end) }
                    end");
                ev.StartStage(ScriptName);
                ev.FlyRound(1, Everyone);
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(2)));

                Race race = ev.GetRaces(1)[0];
                ev.EventManager.ResultManager.SetResult(race, race.Pilots.First(p => p.Name == "P1"), 4, 0, false);
                Assert.Equal(new[] { "P2", "P3", "P4", "P5" }, Assert.Single(ev.Races(2)));
            }
        }

        private static void FlyTwoRounds(ScriptedEvent ev)
        {
            ev.AddScript(ScriptName, Script);
            ev.StartStage(ScriptName);
            ev.FlyRound(1, Everyone);
            ev.FlyRound(2, Everyone);
        }
    }
}
