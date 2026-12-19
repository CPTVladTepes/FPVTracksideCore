using System;
using System.Linq;
using Xunit;

namespace RaceLib.Tests
{
    /// <summary>
    /// The time of a race result runs from the start of the pilot to the end of their last lap, holeshot included.
    /// </summary>
    public class ResultTimeTests
    {
        private const string ScriptName = "one_race.lua";

        private const string Script = @"
            function generate(round, pilots, channels, options)
                round.event_type = 'Race'
                return { map(pilots, function(p) return p.id end) }
            end";

        [Fact]
        public void TheHoleshotCountsInTheTimeOfAResult()
        {
            using (ScriptedEvent ev = new ScriptedEvent(4, 4))
            {
                ev.AddScript(ScriptName, Script);
                ev.StartStage(ScriptName);
                Race race = ev.GetRaces(1)[0];
                ev.FlyRace(race, new Flight("P1", 3, 70), new Flight("P2", 3, 75, Holeshot: 20), new Flight("P3", 0, 4));

                Assert.Equal(new[] { "P1 70", "P2 75", "P3 4", "P4 0" }, GetTimes(ev, race));
            }
        }

        [Fact]
        public void TheTimeOfAHandicappedPilotRunsFromTheirOwnStart()
        {
            using (ScriptedEvent ev = new ScriptedEvent(4, 4))
            {
                ev.AddScript(ScriptName, Script);
                ev.StartStage(ScriptName);
                Race race = ev.GetRaces(1)[0];
                race.PilotChannelsSafe.First(pc => pc.Pilot.Name == "P2").HandicapOffset = TimeSpan.FromSeconds(5);
                ev.FlyRace(race, new Flight("P1", 3, 70), new Flight("P2", 3, 75, Holeshot: 7));

                Assert.Equal(new[] { "P1 70", "P2 70" }, GetTimes(ev, race).Take(2));
            }
        }

        // Pilots and rounded times, in finishing order.
        private static string[] GetTimes(ScriptedEvent ev, Race race)
        {
            return ev.EventManager.ResultManager.GetResults(race)
                .OrderBy(r => r.Position)
                .Select(r => r.Pilot.Name + " " + Math.Round(r.Time.TotalSeconds, 3))
                .ToArray();
        }
    }
}
