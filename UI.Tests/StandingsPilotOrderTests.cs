using RaceLib;
using RaceLib.Format;
using System;
using System.Linq;
using UI.Nodes.Rounds;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Pilots given to a format added from a standings card.
    /// </summary>
    public class StandingsPilotOrderTests
    {
        private readonly Pilot[] pilots = Enumerable.Range(1, 4).Select(i => new Pilot { ID = Guid.NewGuid(), Name = "P" + i }).ToArray();

        [Fact]
        public void PilotsFollowTheOrderOfTheStandings()
        {
            StandingsResult standings = MakeStandings(pilots[2].ID, pilots[0].ID, pilots[1].ID);

            Assert.Equal(new[] { "P3", "P1", "P2" }, GetNames(standings));
        }

        [Fact]
        public void StandingsWithoutPilotsGiveEveryPilotOfTheEvent()
        {
            Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, GetNames(MakeStandings(null, null)));
            Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, GetNames(null));
        }

        private string[] GetNames(StandingsResult standings)
        {
            return EventStandingsResultNode.OrderPilots(pilots, standings).Select(p => p.Name).ToArray();
        }

        private static StandingsResult MakeStandings(params Guid?[] pilotIds)
        {
            return new StandingsResult { Rows = pilotIds.Select(id => new StandingsRow { PilotId = id }).ToArray() };
        }
    }
}
