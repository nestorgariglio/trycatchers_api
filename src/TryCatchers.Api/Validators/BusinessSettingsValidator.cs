using System.Globalization;
using TryCatchers.Api.DTOs;

namespace TryCatchers.Api.Validators;

public static class BusinessSettingsValidator
{
    public static List<string> Validate(UpdateBusinessSettingsRequest request)
    {
        var errors = new List<string>();

        if (request.MinCancellationHours < 0)
        {
            errors.Add("MinCancellationHours no puede ser negativo.");
        }

        foreach (var day in request.Schedule)
        {
            if (day.DayOfWeek < 0 || day.DayOfWeek > 6)
            {
                errors.Add("DayOfWeek debe estar entre 0 y 6.");
                continue;
            }

            var validShifts = new List<(TimeOnly Open, TimeOnly Close)>();

            foreach (var shift in day.Shifts)
            {
                bool validOpen = TimeOnly.TryParseExact(
                    shift.OpenTime,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var openTime
                );

                bool validClose = TimeOnly.TryParseExact(
                    shift.CloseTime,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var closeTime
                );

                if (!validOpen || !validClose)
                {
                    errors.Add("Los horarios deben tener el formato HH:mm.");
                    continue;
                }

                if (openTime >= closeTime)
                {
                    errors.Add("La hora de apertura debe ser anterior al cierre.");
                    continue;
                }

                validShifts.Add((openTime, closeTime));
            }

            for (int i = 0; i < validShifts.Count; i++)
            {
                for (int j = i + 1; j < validShifts.Count; j++)
                {
                    bool overlap =
                        validShifts[i].Open < validShifts[j].Close &&
                        validShifts[j].Open < validShifts[i].Close;

                    if (overlap)
                    {
                        errors.Add(
                            $"Los turnos del día {day.DayOfWeek} se superponen."
                        );
                    }
                }
            }
        }

        return errors;
    }
}