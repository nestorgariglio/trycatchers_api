using System;
using System.Collections.Generic;
using System.Text;

namespace TryCatchers.Domain.Appointments
{
    public static class AppointmentCreationRules
    {

        public static bool TryCreateInterval(
            TimeOnly start,
            int durationMinutes,
            out TimeRange interval)
        {
            if (durationMinutes <= 0)
            {
                throw new ArgumentOutOfRangeException(

                    nameof(durationMinutes ),
                    durationMinutes,
                    "This service duration must be greater than zeor."
                    );
            }

            var startMinutes = (start.Hour * 60) + start.Minute;

            var endMinutes = startMinutes + durationMinutes;

            if (endMinutes >= 24*60)
            {
                interval = default;
                return false;
                
            }

            interval = new TimeRange(start, TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(endMinutes)));
            return true;
        }

        public static bool FitsInsideOpenShift(
   TimeRange appointment,
   IReadOnlyList<TimeRange> shifts)
        {
            ArgumentNullException.ThrowIfNull(shifts);

            return shifts.Any(shift => shift.Contains(appointment));
        }

        
        public static bool IsFuture(
            DateOnly date,
            TimeOnly start,
            DateTime utcNow,
            TimeZoneInfo timeZone)
        {
            ArgumentNullException.ThrowIfNull(timeZone);

            return BusinessTime.ToUtc(date, start, timeZone) > utcNow;
        }
    }



}

