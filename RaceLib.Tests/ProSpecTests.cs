using System;
using System.Linq;
using Xunit;

namespace RaceLib.Tests
{
    /// <summary>
    /// Events run with scripts/pro_spec.lua. Pilots are named after their qualifying position.
    /// </summary>
    public class ProSpecTests
    {
        private const string ScriptName = "pro_spec.lua";

        [Theory]
        [InlineData(6, 4)]
        [InlineData(9, 4)]
        [InlineData(16, 4)]
        [InlineData(11, 6)]
        [InlineData(8, 8)]
        [InlineData(16, 8)]
        public void RunsAWholeEvent(int pilotCount, int channelCount)
        {
            using (ScriptedEvent ev = Start(pilotCount, channelCount))
            {
                string[] everyone = Names(pilotCount);
                int heats = Math.Max(2, (int)Math.Ceiling(pilotCount / (double)channelCount));

                for (int match = 1; match <= 3; match++)
                {
                    string[][] races = ev.Races(2 * match - 1);
                    Assert.Equal(heats, races.Length);
                    Assert.InRange(races.Max(r => r.Length) - races.Min(r => r.Length), 0, 1);
                    Assert.Equal(everyone, races.SelectMany(r => r).OrderBy(n => Array.IndexOf(everyone, n)));
                    ev.FlyRound(2 * match - 1, everyone);

                    Assert.Equal(4, Assert.Single(ev.Races(2 * match)).Length);
                    ev.FlyRound(2 * match, everyone);
                }

                Assert.Equal(everyone.Take(4), Assert.Single(ev.Races(7)));
                ev.FlyRound(7, everyone);
                ev.FlyRound(8, everyone);

                Assert.Empty(ev.Races(9));
                Assert.Equal(everyone, ev.GetStandings().Rows.Select(r => r.Name));
                Assert.All(ev.Rounds.Take(8), r => Assert.Equal(EventTypes.Race, r.EventType));
            }
        }

        [Fact]
        public void HeatsAreSnakeSeeded()
        {
            using (ScriptedEvent ev = Start(16, 4))
            {
                Assert.Equal(new[]
                {
                    new[] { "P1", "P8", "P9", "P16" },
                    new[] { "P2", "P7", "P10", "P15" },
                    new[] { "P3", "P6", "P11", "P14" },
                    new[] { "P4", "P5", "P12", "P13" },
                }, ev.Races(1));
            }
        }

        /// <summary>
        /// The results of a club event, flown with a spreadsheet that applies the same rules.
        /// </summary>
        [Fact]
        public void MatchesAnEventRunWithTheSpreadsheet()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                Fly(ev, 1, Run("P1", 3, 61.866), Run("P4", 3, 86.937), Run("P5", 0, 3.366), Run("P8", 3, 100.383),
                           Run("P2", 3, 82.340), Run("P3", 3, 93.938), Run("P6", 1, 38.971), Run("P7", 1, 40.149));
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(2)));
                ev.FlyRound(2, "P1", "P4", "P3", "P2");

                Assert.Equal(new[] { new[] { "P1", "P2", "P5", "P8" }, new[] { "P3", "P4", "P6", "P7" } }, ev.Races(3));
                Fly(ev, 3, Run("P1", 1, 35.158), Run("P2", 3, 134.541), Run("P8", 3, 104.874),
                           Run("P4", 3, 90.354), Run("P3", 0, 5.078), Run("P6", 3, 104.956), Run("P7", 3, 127.616));
                Assert.Equal(new[] { "P4", "P6", "P7", "P8" }, Assert.Single(ev.Races(4)));
                ev.FlyRound(4, "P4", "P6", "P8", "P7");

                Assert.Equal(new[] { new[] { "P2", "P4", "P5", "P7" }, new[] { "P1", "P3", "P6", "P8" } }, ev.Races(5));
                Fly(ev, 5, Run("P4", 3, 82.923), Run("P2", 0, 2.449), Run("P5", 3, 93.578),
                           Run("P6", 3, 110.962), Run("P8", 1, 42.608), Run("P1", 3, 117.283), Run("P3", 0, 3.046));
                Assert.Equal(new[] { "P1", "P4", "P5", "P6" }, Assert.Single(ev.Races(6)));
                ev.FlyRound(6, "P1", "P4", "P5", "P6");

                Assert.Equal(new[] { "P1", "P4", "P6", "P8" }, Assert.Single(ev.Races(7)));
                Assert.Equal(new[] { "P4 250", "P1 234", "P6 160", "P8 144", "P2 126", "P3 118", "P5 110", "P7 103" }, Totals(ev));

                ev.FlyRound(7, "P4", "P6", "P8", "P1");
                ev.FlyRound(8, "P1", "P4", "P6", "P8");
                ev.FlyRound(9, "P1", "P4", "P8", "P6");

                Assert.Empty(ev.Races(10));
                Assert.Equal(new[] { "P1 6", "P4 5", "P6 9", "P8 10" }, FinalRanking(ev));
            }
        }

        [Fact]
        public void PilotsBehindTheWinnerAreRankedOnTheirPlaces()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                for (int round = 1; round <= 6; round++)
                    ev.FlyRound(round, Names(8));

                ev.FlyRound(7, "P1", "P3", "P2", "P4");
                ev.FlyRound(8, "P4", "P2", "P1", "P3");
                ev.FlyRound(9, "P4", "P3", "P2", "P1");
                Assert.Empty(ev.Races(10));

                // P1 won a race, but the last race decides between three pilots with the same places.
                Assert.Equal(new[] { "P4 6", "P3 8", "P2 8", "P1 8" }, FinalRanking(ev));
            }
        }

        [Fact]
        public void ATieForTheLastGrandFinalSeatIsFlownOff()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                FlyTiedMatches(ev);

                Assert.Equal(new[] { "P2", "P3" }, Assert.Single(ev.Races(7)));
                Assert.Equal(new[] { "1st", "2nd", "3rd", "4th", "4th", "6th", "7th", "8th" }, ev.GetStandings().Rows.Select(r => r.Values.Last()));

                ev.FlyRound(7, "P3", "P2");
                Assert.Equal(new[] { "P1", "P3", "P4", "P5" }, Assert.Single(ev.Races(8)));

                // P3 won the race off: two more wins are needed.
                Assert.All(FinalPoints(ev), p => Assert.Equal("", p));
                ev.FlyRound(8, "P3", "P1", "P4", "P5");
                Assert.Equal(new[] { "1", "2", "3", "4", "" }, FinalPoints(ev).Take(5));
                Assert.Equal(new[] { "P1", "P3", "P4", "P5" }, Assert.Single(ev.Races(9)));
                ev.FlyRound(9, "P3", "P1", "P4", "P5");
                Assert.Empty(ev.Races(10));

                Assert.Equal(new[] { "P3", "P1", "P4", "P5", "P2" }, ev.GetStandings().Rows.Take(5).Select(r => r.Name));
                Assert.Equal(new[] { "2", "4", "6", "8", "" }, FinalPoints(ev).Take(5));
            }
        }

        [Fact]
        public void TiedPilotsWhoAllQualifyAreNotFlownOff()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                FlyMatch(ev, 1, "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8");
                FlyMatch(ev, 2, "P1", "P4", "P2", "P5", "P3", "P6", "P7", "P8");
                FlyMatch(ev, 3, "P1", "P4", "P3", "P5", "P6", "P7", "P2", "P8");

                Assert.Contains("P2 165", Totals(ev));
                Assert.Contains("P3 165", Totals(ev));
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(7)));
                Assert.Equal("Grand Final 1", ev.Rounds[6].Name);
            }
        }

        [Fact]
        public void ATiedRaceOffIsFlownAgain()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                FlyTiedMatches(ev);

                ev.FlyRound(7);
                Assert.Empty(ev.Races(8));

                ev.FlyRound(7, "P2", "P3");
                Assert.Equal(new[] { "P1", "P2", "P4", "P5" }, Assert.Single(ev.Races(8)));
            }
        }

        [Fact]
        public void PilotsWhoDidNotStartRankLast()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                Fly(ev, 1, Run("P1", 3, 60), Run("P2", 3, 61), Run("P8", 0, 4), Run("P7", 0, 5));

                Assert.Equal(new[] { "P1", "P2", "P7", "P8" }, Assert.Single(ev.Races(2)));
            }
        }

        [Fact]
        public void TheHoleshotCountsInTheTimeOfAHeat()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                Fly(ev, 1, Run("P1", 3, 60), Run("P4", 3, 70),
                           Run("P2", 3, 61), Run("P6", 3, 72), new Flight("P3", 3, 75, Holeshot: 20));

                Assert.Equal(new[] { "P1", "P2", "P4", "P6" }, Assert.Single(ev.Races(2)));
            }
        }

        [Fact]
        public void TheMatchFinalFillsUpAsHeatsFinish()
        {
            using (ScriptedEvent ev = Start(12, 4))
            {
                string[] everyone = Names(12);
                Race[] heats = ev.GetRaces(1);

                ev.FlyRace(heats[1], everyone);
                Assert.Equal(new[] { "P2" }, Assert.Single(ev.Races(2)));
                Assert.Equal("Match 1 Final", ev.Rounds[1].Name);

                ev.FlyRace(heats[0], everyone);
                Assert.Equal(new[] { "P1", "P2" }, Assert.Single(ev.Races(2)));

                ev.FlyRace(heats[2], everyone);
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(2)));
            }
        }

        [Fact]
        public void AHeatNobodyStartedLeavesTheMatchFinalEmpty()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRace(ev.GetRaces(1)[0], new string[0]);
                Assert.Empty(Assert.Single(ev.Races(2)));

                ev.FlyRace(ev.GetRaces(1)[1], Names(8));
                Assert.Equal(4, Assert.Single(ev.Races(2)).Length);
            }
        }

        [Fact]
        public void ACorrectedHeatChangesTheMatchFinal()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(2)));

                CorrectResult(ev, 1, "P1", 4);
                CorrectResult(ev, 1, "P5", 1);
                Assert.Equal(new[] { "P1", "P2", "P3", "P5" }, Assert.Single(ev.Races(2)));
            }
        }

        [Fact]
        public void StandingsShowTimesAndPointsAsSoonAsTheyAreKnown()
        {
            using (ScriptedEvent ev = Start(6, 4))
            {
                Race[] heats = ev.GetRaces(1);

                ev.FlyRace(heats[0], Run("P1", 3, 60), Run("P4", 2, 45.5), Run("P5", 0, 4));
                Assert.Equal(new[] { "Pilot", "Match 1", "P1", "Match 2", "P2", "Match 3", "P3", "Total", "Wins", "Final", "Rank" }, ev.GetStandings().Headings.Prepend("Pilot"));
                Assert.Equal(new[]
                {
                    "P1 60.00 -", "P2 - -", "P3 - -", "P4 2L 45.50 -", "P5 0L 4.00 -", "P6 - -",
                }, FirstMatch(ev).OrderBy(r => r));

                // The last two places are known before the final.
                ev.FlyRace(heats[1], Run("P2", 3, 61), Run("P3", 1, 30));
                Assert.Equal(new[] { "P1 1st", "P2 1st", "P3 1st", "P4 1st", "P5 5th", "P6 6th" }, Ranks(ev).OrderBy(r => r));
                Assert.Equal(new[] { "P5 0L 4.00 41", "P6 0L 34" }, FirstMatch(ev).Skip(4));
                Assert.All(FirstMatch(ev).Take(4), r => Assert.EndsWith(" -", r));

                ev.FlyRound(2, "P3", "P1", "P2", "P4");
                Assert.Equal(new[] { "P3 1st", "P1 2nd", "P2 3rd", "P4 4th", "P5 5th", "P6 6th" }, Ranks(ev));
                Assert.Equal("P3 1L 30.00 100", FirstMatch(ev)[0]);
                Assert.All(ev.GetStandings().Rows, r => Assert.Equal("-", r.Values[2]));
                Assert.All(ev.GetStandings().Rows, r => Assert.Equal("", r.Values[4]));
            }
        }

        [Fact]
        public void ALateCorrectionLeavesAStartedRoundAlone()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                string[] everyone = Names(8);
                ev.FlyRound(1, everyone);
                ev.FlyRound(2, everyone);
                string[][] before = ev.Races(3);
                ev.FlyRace(ev.GetRaces(3)[0], everyone);

                CorrectResult(ev, 2, "P4", 1);

                Assert.Equal(before, ev.Races(3));
            }
        }

        [Fact]
        public void ACorrectionBeforeTheNextRoundReseedsIt()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                ev.FlyRound(2, "P1", "P2", "P3", "P4");
                CorrectResult(ev, 2, "P1", 4);
                CorrectResult(ev, 2, "P4", 1);

                Assert.Equal(new[] { new[] { "P1", "P4", "P5", "P8" }, new[] { "P2", "P3", "P6", "P7" } }.Select(r => r.OrderBy(n => n)), ev.Races(3).Select(r => r.OrderBy(n => n)));
            }
        }

        [Fact]
        public void ContinuesAfterTheEventIsReopened()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                FlyTiedMatches(ev);
                ev.Reopen();
                ev.FlyRound(7, "P3", "P2");
                ev.Reopen();

                Assert.Equal(new[] { "P1", "P3", "P4", "P5" }, Assert.Single(ev.Races(8)));
                Assert.Equal("Race Off", ev.Rounds[6].Name);
                Assert.All(ev.Rounds, r => Assert.Equal(EventTypes.Race, r.EventType));
            }
        }

        [Theory]
        [InlineData(17, 8)]
        [InlineData(13, 3)]
        public void RefusesFieldsItCannotRun(int pilotCount, int channelCount)
        {
            using (ScriptedEvent ev = Start(pilotCount, channelCount))
            {
                Assert.Empty(ev.Races(1));
            }
        }

        // P1 wins every match, P2 and P3 share 165 points and the last grand final seat.
        private static void FlyTiedMatches(ScriptedEvent ev)
        {
            FlyMatch(ev, 1, "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8");
            FlyMatch(ev, 2, "P1", "P4", "P2", "P5", "P3", "P6", "P7", "P8");
            FlyMatch(ev, 3, "P1", "P5", "P3", "P4", "P6", "P7", "P2", "P8");
        }

        private static void FlyMatch(ScriptedEvent ev, int match, params string[] ranking)
        {
            ev.FlyRound(2 * match - 1, ranking);
            ev.FlyRound(2 * match, ranking);
        }

        private static void Fly(ScriptedEvent ev, int stageIndex, params Flight[] flights)
        {
            foreach (Race race in ev.GetRaces(stageIndex))
                ev.FlyRace(race, flights);
        }

        private static Flight Run(string pilot, int laps, double seconds)
        {
            return new Flight(pilot, laps, seconds);
        }

        private static void CorrectResult(ScriptedEvent ev, int stageIndex, string pilot, int position)
        {
            Race race = ev.GetRaces(stageIndex).First(r => r.Pilots.Any(p => p.Name == pilot));
            ev.EventManager.ResultManager.SetResult(race, race.Pilots.First(p => p.Name == pilot), position, 0, false);
        }

        private static string[] Totals(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Select(r => r.Name + " " + r.Values[r.Values.Length - 4]).ToArray();
        }

        private static string[] FinalRanking(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Take(4).Select(r => r.Name + " " + r.Values[r.Values.Length - 2]).ToArray();
        }

        private static string[] FinalPoints(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Select(r => r.Values[r.Values.Length - 2]).ToArray();
        }

        private static string[] Ranks(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Select(r => r.Name + " " + r.Values.Last()).ToArray();
        }

        // Time and points of every pilot in the first match.
        private static string[] FirstMatch(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Select(r => r.Name + " " + r.Values[0] + " " + r.Values[1]).ToArray();
        }

        private static string[] Names(int count)
        {
            return Enumerable.Range(1, count).Select(i => "P" + i).ToArray();
        }

        private static ScriptedEvent Start(int pilotCount, int channelCount)
        {
            ScriptedEvent ev = new ScriptedEvent(pilotCount, channelCount);
            ev.StartStage(ScriptName);
            return ev;
        }
    }
}
