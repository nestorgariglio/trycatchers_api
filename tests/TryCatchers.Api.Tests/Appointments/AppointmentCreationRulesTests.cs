using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TryCatchers.Domain.Appointments;

namespace TryCatchers.Api.Tests.Appointments
{
    public class AppointmentCreationRulesTests
    {

        private static readonly TimeZoneInfo BuenosAires =
       TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

        private static TimeOnly At(string time) =>
            TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);

        private static TimeRange Range(string start, string end) => new(At(start), At(end));

        [Theory]
        [InlineData("09:00", 30, "09:30")]
        [InlineData("00:00", 60, "01:00")]
        [InlineData("23:00", 59, "23:59")]
        public void TryCreateInterval_WhenItEndsBeforeMidnight_ReturnsInterval(
            string start,
            int durationMinutes,
            string expectedEnd)
        {
            var created = AppointmentCreationRules.TryCreateInterval(
                At(start),
                durationMinutes,
                out var interval);

            Assert.True(created);
            Assert.Equal(At(start), interval.Start);
            Assert.Equal(At(expectedEnd), interval.End);
            Assert.Equal(durationMinutes, interval.DurationMinutes);
        }

        [Theory]
        [InlineData("23:30", 30)]
        [InlineData("23:45", 20)]
        public void TryCreateInterval_WhenItCrossesMidnight_ReturnsFalse(
            string start,
            int durationMinutes)
        {
            var created = AppointmentCreationRules.TryCreateInterval(
                At(start),
                durationMinutes,
                out _);

            Assert.False(created);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void TryCreateInterval_WithNonPositiveDuration_Throws(int durationMinutes)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                AppointmentCreationRules.TryCreateInterval(At("09:00"), durationMinutes, out _));
        }

        [Fact]
        public void FitsInsideOpenShift_WhenInsideASingleShift_ReturnsTrue()
        {
            var shifts = new[] { Range("09:00", "13:00"), Range("16:00", "20:00") };

            Assert.True(AppointmentCreationRules.FitsInsideOpenShift(Range("09:00", "09:30"), shifts));
            Assert.True(AppointmentCreationRules.FitsInsideOpenShift(Range("12:30", "13:00"), shifts));
            Assert.True(AppointmentCreationRules.FitsInsideOpenShift(Range("16:00", "17:00"), shifts));
        }

        [Fact]
        public void FitsInsideOpenShift_WhenItSpansTheGapBetweenShifts_ReturnsFalse()
        {
            var shifts = new[] { Range("09:00", "13:00"), Range("16:00", "20:00") };

            Assert.False(AppointmentCreationRules.FitsInsideOpenShift(Range("12:45", "13:15"), shifts));
        }

        [Fact]
        public void FitsInsideOpenShift_WhenItEndsAfterClose_ReturnsFalse()
        {
            var shifts = new[] { Range("09:00", "18:00") };

            Assert.False(AppointmentCreationRules.FitsInsideOpenShift(Range("17:45", "18:15"), shifts));
        }

        [Fact]
        public void FitsInsideOpenShift_WithNoShifts_ReturnsFalse()
        {
            Assert.False(AppointmentCreationRules.FitsInsideOpenShift(
                Range("09:00", "09:30"),
                []));
        }

        [Fact]
        public void IsFuture_ComparesAgainstTheBusinessTimeZone()
        {
            var date = new DateOnly(2026, 12, 18);
            var start = At("09:00");

            // 09:00 in Buenos Aires (UTC-3) is 12:00 UTC.
            Assert.True(AppointmentCreationRules.IsFuture(
                date,
                start,
                new DateTime(2026, 12, 18, 11, 59, 0, DateTimeKind.Utc),
                BuenosAires));

            Assert.False(AppointmentCreationRules.IsFuture(
                date,
                start,
                new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc),
                BuenosAires));

            Assert.False(AppointmentCreationRules.IsFuture(
                date,
                start,
                new DateTime(2026, 12, 18, 12, 0, 1, DateTimeKind.Utc),
                BuenosAires));
        }


    }
}
