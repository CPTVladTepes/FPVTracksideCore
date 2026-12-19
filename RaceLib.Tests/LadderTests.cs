using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RaceLib.Tests
{
    /// <summary>
    /// Events run with scripts/ladder.lua. Pilots are named after their qualifying position.
    /// </summary>
    public class LadderTests
    {
        private const string ScriptName = "ladder.lua";

        [Theory]
        [InlineData(8, 4)]
        [InlineData(9, 4)]
        [InlineData(13, 4)]
        [InlineData(16, 4)]
        [InlineData(10, 6)]
        [InlineData(16, 6)]
        [InlineData(8, 8)]
        [InlineData(15, 8)]
        public void NeighbouringGroupsSwapOnePilotEachRound(int pilotCount, int channelCount)
        {
            using (ScriptedEvent ev = Start(pilotCount, channelCount))
            {
                string[] everyone = Names(pilotCount);
                int count = Math.Max(2, (int)Math.Ceiling(pilotCount / (double)channelCount));
                string[][] groups = Split(everyone, count);
                Dictionary<string, int> totals = everyone.ToDictionary(n => n, n => 0);

                for (int round = 1; round <= 4; round++)
                {
                    Assert.Equal(groups.Select(Sort), ev.Races(round));

                    // A different order each round, so pilots move.
                    string[] order = everyone.Skip(round * 3).Concat(everyone.Take(round * 3)).ToArray();
                    ev.FlyRound(round, order);

                    groups = groups.Select(g => order.Where(g.Contains).ToArray()).ToArray();
                    string[] places = groups.SelectMany(g => g).ToArray();
                    foreach (string name in everyone)
                        totals[name] += Array.IndexOf(places, name) + 1;

                    for (int i = 0; i < count - 1; i++)
                        (groups[i][groups[i].Length - 1], groups[i + 1][0]) = (groups[i + 1][0], groups[i][groups[i].Length - 1]);
                }

                Dictionary<string, string> shown = ev.GetStandings().Rows.ToDictionary(r => r.Name, r => r.Values[r.Values.Length - 2]);
                Assert.Equal(totals.ToDictionary(t => t.Key, t => t.Value.ToString()), shown);
                Assert.Equal(totals.Values.OrderBy(t => t).Select(t => t.ToString()), ev.GetStandings().Rows.Select(r => shown[r.Name]));
            }
        }

        [Fact]
        public void TheNextRoundFillsUpAsGroupsFinish()
        {
            using (ScriptedEvent ev = Start(12, 4))
            {
                string[] everyone = Names(12);
                Race[] groups = ev.GetRaces(1);

                ev.FlyRace(groups[1], everyone);
                Assert.Equal(new[] { new string[0], new[] { "P6", "P7" }, new string[0] }, ev.Races(2));

                ev.FlyRace(groups[0], everyone);
                Assert.Equal(new[] { new[] { "P1", "P2", "P3", "P5" }, new[] { "P4", "P6", "P7" }, new string[0] }, ev.Races(2));

                ev.FlyRace(groups[2], everyone);
                Assert.Equal(new[] { new[] { "P1", "P2", "P3", "P5" }, new[] { "P4", "P6", "P7", "P9" }, new[] { "P8", "P10", "P11", "P12" } }, ev.Races(2));
            }
        }

        [Fact]
        public void PilotsWhoStayInTheirGroupKeepTheirChannel()
        {
            using (ScriptedEvent ev = Start(12, 4))
            {
                string[] everyone = Names(12);
                foreach (Race race in ev.GetRaces(1).Reverse())
                    ev.FlyRace(race, everyone);

                Race[] before = ev.GetRaces(1);
                Race[] after = ev.GetRaces(2);
                for (int i = 0; i < before.Length; i++)
                {
                    Pilot[] staying = before[i].Pilots.Intersect(after[i].Pilots).ToArray();
                    Assert.NotEmpty(staying);
                    Assert.All(staying, p => Assert.Equal(before[i].GetChannel(p), after[i].GetChannel(p)));
                }
            }
        }

        [Fact]
        public void StandingsOnlyCountFinishedRounds()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRace(ev.GetRaces(1)[0], "P2", "P1", "P3", "P4");
                Assert.Equal(new[] { "R1", "Total", "Rank" }, ev.GetStandings().Headings);
                Assert.Equal(new[] { "P1 2 - -", "P2 1 - -", "P3 3 - -", "P4 4 - -", "P5 - - -", "P6 - - -", "P7 - - -", "P8 - - -" }, Rows(ev).OrderBy(r => r));

                ev.FlyRace(ev.GetRaces(1)[1], Names(8));
                Assert.Equal(new[] { "P2 1 1 1st", "P1 2 2 2nd", "P3 3 3 3rd", "P4 4 4 4th", "P5 5 5 5th", "P6 6 6 6th", "P7 7 7 7th", "P8 8 8 8th" }, Rows(ev));

                // P5 came up and wins: their round shows, but does not count yet.
                ev.FlyRace(ev.GetRaces(2)[0], "P5", "P1", "P2", "P3");
                Assert.Equal("P5 5 1 5 5th", Rows(ev)[4]);

                ev.FlyRace(ev.GetRaces(2)[1], Names(8));
                // P1 and P2 have the same total, P2 has the best round.
                Assert.Equal(new[] { "P1 2 2 4 2nd", "P2 1 3 4 1st", "P5 5 1 6 3rd" }, Sorted(ev, "P1", "P2", "P5"));
            }
        }

        [Fact]
        public void PilotsWhoDidNotStartShareTheSamePlace()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, "P1", "P2", "P5", "P6", "P7", "P8");

                Assert.Equal(new[] { "P3 3 3 3rd", "P4 3 3 3rd" }, Sorted(ev, "P3", "P4"));
                Assert.Equal(4, ev.Races(2)[0].Length);
                Assert.Equal(Names(8), ev.Races(2).SelectMany(r => r).OrderBy(n => n));
            }
        }

        [Fact]
        public void TheWorstRankedPilotWhoDidNotStartGoesDown()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                // P3 beat P1 in round 2, but P1 has the best total: 4 against 5.
                ev.FlyRound(1, Names(8));
                ev.FlyRound(2, "P2", "P3", "P1", "P5", "P4", "P6", "P7", "P8");
                ev.FlyRound(3, "P2", "P4", "P5", "P6", "P7", "P8");

                Assert.Equal(new[] { "P1", "P2", "P4", "P5" }, ev.Races(4)[0]);
            }
        }

        [Fact]
        public void QualifyingDecidesWhoGoesDownInTheFirstRound()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.Reopen();
                ev.FlyRound(1, "P4", "P2", "P5", "P6", "P7", "P8");

                Assert.Equal(new[] { "P1", "P2", "P4", "P5" }, ev.Races(2)[0]);
            }
        }

        [Fact]
        public void TheRankingDecidesWhoMovesWhenNobodyStarts()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, "P4", "P3", "P2", "P1", "P5", "P6", "P7", "P8");
                ev.FlyRound(2);

                // P5 is the worst ranked of the first group, P1 the best ranked of the second.
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, ev.Races(3)[0]);
            }
        }

        [Fact]
        public void ACorrectionOnlyChangesARoundThatHasNotStarted()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                ev.CorrectResult(1, "P4", 1);
                ev.CorrectResult(1, "P1", 4);
                string[][] corrected = { new[] { "P2", "P3", "P4", "P5" }, new[] { "P1", "P6", "P7", "P8" } };
                Assert.Equal(corrected, ev.Races(2));

                ev.FlyRace(ev.GetRaces(2)[0], Names(8));
                ev.CorrectResult(1, "P4", 4);
                ev.CorrectResult(1, "P1", 1);
                Assert.Equal(corrected, ev.Races(2));
            }
        }

        [Fact]
        public void ContinuesAfterTheEventIsReopened()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                ev.Reopen();
                ev.FlyRound(2, Names(8));

                Assert.Equal(new[] { new[] { "P1", "P2", "P3", "P4" }, new[] { "P5", "P6", "P7", "P8" } }, ev.Races(3));
                Assert.All(ev.Rounds, r => Assert.Equal(EventTypes.Race, r.EventType));
            }
        }

        [Fact]
        public void TheStageContinuesAfterTheNextRoundIsRemoved()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                ev.FlyRound(2, Names(8));
                string[][] prepared = ev.Races(3);

                ev.EventManager.RoundManager.RemoveRound(ev.Rounds[2]);
                ev.EventManager.RoundManager.ContinueStage(ev.Stage);
                Assert.Equal(3, ev.Rounds.Length);
                Assert.Equal(prepared, ev.Races(3));
                Assert.Equal("Ladder 3", ev.Rounds[2].Name);

                // The next round is already there.
                ev.EventManager.RoundManager.ContinueStage(ev.Stage);
                Assert.Equal(3, ev.Rounds.Length);
                Assert.Equal(prepared, ev.Races(3));
            }
        }

        [Fact]
        public void AChaseTheAceFinalCanFollow()
        {
            using (ScriptedEvent ev = Start(8, 4))
            {
                ev.FlyRound(1, Names(8));
                ev.FlyRound(2, "P5", "P3", "P2", "P1", "P4", "P6", "P7", "P8");
                Pilot[] ranking = ev.GetStandings().Rows.Select(r => ev.Pilots.First(p => p.ID == r.PilotId)).ToArray();
                string[] best = Sort(ranking.Take(4).Select(p => p.Name));

                ev.EventManager.RoundManager.RemoveRound(ev.Rounds[2]);
                ev.StartStage("chase_the_ace.lua", ranking);
                Assert.Equal(best, Assert.Single(ev.Races(1)));

                ev.FlyRound(1, best);
                ev.FlyRound(2, best);
                Assert.Empty(ev.Races(3));
                Assert.Equal(best[0], ev.GetStandings().Rows[0].Name);
            }
        }

        private static string[] Rows(ScriptedEvent ev)
        {
            return ev.GetStandings().Rows.Select(r => r.Name + " " + string.Join(" ", r.Values)).ToArray();
        }

        private static string[] Sorted(ScriptedEvent ev, params string[] names)
        {
            return Rows(ev).Where(r => names.Contains(r.Split(' ')[0])).OrderBy(r => r).ToArray();
        }

        private static string[] Sort(IEnumerable<string> names)
        {
            return names.OrderBy(n => int.Parse(n.Substring(1))).ToArray();
        }

        // Equal groups, the larger ones first.
        private static string[][] Split(string[] names, int count)
        {
            int[] sizes = Enumerable.Range(0, count).Select(i => names.Length / count + (i < names.Length % count ? 1 : 0)).ToArray();
            return sizes.Select((size, i) => names.Skip(sizes.Take(i).Sum()).Take(size).ToArray()).ToArray();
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
