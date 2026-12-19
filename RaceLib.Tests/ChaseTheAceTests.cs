using System.Linq;
using Xunit;

namespace RaceLib.Tests
{
    /// <summary>
    /// Events run with scripts/chase_the_ace.lua. Pilots are named after their qualifying position.
    /// </summary>
    public class ChaseTheAceTests
    {
        private const string ScriptName = "chase_the_ace.lua";

        [Fact]
        public void TheRaceTakesEveryChannel()
        {
            using (ScriptedEvent ev = new ScriptedEvent(8, 6))
            {
                ev.StartStage(ScriptName);

                Assert.Equal(new[] { "P1", "P2", "P3", "P4", "P5", "P6" }, Assert.Single(ev.Races(1)));
            }
        }

        [Fact]
        public void SeatsLimitsTheNumberOfPilots()
        {
            using (ScriptedEvent ev = new ScriptedEvent(8, 6))
            {
                ev.EditScript(ScriptName, "SEATS = nil", "SEATS = 4");
                ev.StartStage(ScriptName);
                ev.FlyRace(ev.GetRaces(1)[0], "P4", "P3", "P2", "P1");

                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(1)));
                Assert.Equal(new[] { "P1", "P2", "P3", "P4" }, Assert.Single(ev.Races(2)));
            }
        }
    }
}
