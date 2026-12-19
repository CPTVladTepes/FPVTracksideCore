using UI.Nodes.Rounds;
using Xunit;

namespace UI.Tests
{
    public class StandingsPilotNodeTests
    {
        [Fact]
        public void ColumnsFitTheirLongestValue()
        {
            int[] widths = StandingsPilotNode.GetValueWidths(new[]
            {
                new[] { "M1", "Time" },
                new[] { "41", "2L 45.50" },
                new[] { "-" },
            });

            Assert.Equal(new[] { 25, 72 }, widths);
        }

        [Fact]
        public void NoRowsHaveNoColumns()
        {
            Assert.Empty(StandingsPilotNode.GetValueWidths(new string[0][]));
        }
    }
}
