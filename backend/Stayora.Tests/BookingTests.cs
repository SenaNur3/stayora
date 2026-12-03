using Stayora.Application;
using Stayora.Domain;
using Xunit;

namespace Stayora.Tests;

public sealed class BookingTests
{
    private static readonly DateOnly Today = BookingRules.Today;

    [Theory]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Confirmed, true)]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Rejected, true)]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Cancelled, true)]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Completed, false)]
    [InlineData(ReservationStatus.Cancelled, ReservationStatus.Confirmed, false)]
    [InlineData(ReservationStatus.Rejected, ReservationStatus.Confirmed, false)]
    [InlineData(ReservationStatus.Confirmed, ReservationStatus.Completed, false)]
    public void EnforcesStateTransitions(ReservationStatus current, ReservationStatus target, bool allowed)
    {
        var reservation = new Reservation { Number = "TEST", Status = current, CheckInDate = Today.AddDays(1), CheckOutDate = Today.AddDays(2) };
        Assert.Equal(allowed, reservation.CanTransitionTo(target, Today));
    }

    [Fact]
    public void CompletesAfterCheckout()
    {
        var reservation = new Reservation { Number = "TEST", Status = ReservationStatus.Confirmed, CheckInDate = Today.AddDays(-2), CheckOutDate = Today };
        Assert.True(reservation.CanTransitionTo(ReservationStatus.Completed, Today));
        Assert.False(reservation.CanTransitionTo(ReservationStatus.Cancelled, Today));
    }

    [Fact]
    public void RejectsEmptyGuestListAndInvertedDates()
    {
        var invalid = new BookingInput(Guid.Empty, Today.AddDays(2), Today.AddDays(1), []);
        var errors = new BookingValidator().Validate(invalid).Errors;
        Assert.Contains(errors, x => x.PropertyName == nameof(BookingInput.RoomId));
        Assert.Contains(errors, x => x.PropertyName == nameof(BookingInput.CheckOutDate));
        Assert.Contains(errors, x => x.PropertyName == nameof(BookingInput.Guests));
    }

    [Fact]
    public void ComputesNightsAndRoundsTax()
    {
        Assert.Equal(3, BookingRules.Nights(Today, Today.AddDays(3)));
        Assert.Equal(17.24m, BookingRules.Tax(172.35m));
    }
}
