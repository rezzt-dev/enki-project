using enki.ViewModels;
using Xunit;

namespace enki.Tests.ViewModels;

/// <summary>Cuántos chips enseña una casilla del mes: tres como siempre, o los que quepan dejando sitio a «+N».</summary>
public class CalendarMonthDayCapacityTests
{
    [Theory]
    [InlineData(2, null, 2)]
    [InlineData(5, null, 3)]
    [InlineData(2, 2, 2)]
    [InlineData(5, 2, 1)]
    [InlineData(5, 4, 3)]
    [InlineData(3, 3, 3)]
    [InlineData(4, 1, 1)]
    public void VisibleCount_LeavesRoomForTheOverflow(int items, int? lines, int expected) =>
        Assert.Equal(expected, CalendarMonthDayViewModel.VisibleCount(items, lines));
}
