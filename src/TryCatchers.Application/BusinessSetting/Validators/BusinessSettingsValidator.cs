using System.Globalization;
using TryCatchers.Application.BusinessSettings.DTOs;

namespace TryCatchers.Application.BusinessSettings.Validators;

public static class BusinessSettingsValidator
{
    public static List<string> Validate(UpdateBusinessSettingsRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.BusinessName))
            errors.Add("El nombre del negocio es obligatorio.");

        if (request.MinCancellationHours < 0)
            errors.Add("Las horas mínimas para cancelar no pueden ser negativas.");

        if (!IsValidIanaTimeZone(request.Timezone))
            errors.Add("La zona horaria debe ser una zona IANA válida.");

        if (request.Schedule is null)
        {
            errors.Add("El horario semanal es obligatorio.");
            return errors;
        }

        if (request.Schedule.Count != 7)
            errors.Add("El horario debe contener exactamente siete días.");

        if (request.Schedule.Any(day => day is null))
        {
            errors.Add("El horario contiene un día inválido.");
            return errors;
        }

        if (request.Schedule.Select(day => day.DayOfWeek).Distinct().Count() != 7)
            errors.Add("No puede haber días repetidos en el horario.");

        foreach (var day in request.Schedule)
        {
            if (day.DayOfWeek < 0 || day.DayOfWeek > 6)
            {
                errors.Add("Los días de la semana deben estar entre 0 y 6.");
                continue;
            }

            if (day.Shifts is null)
            {
                errors.Add($"Los turnos del día {day.DayOfWeek} no pueden ser nulos.");
                continue;
            }

            if (!day.IsOpen && day.Shifts.Count > 0)
            {
                errors.Add($"El día {day.DayOfWeek} está cerrado y no debe tener horarios.");
                continue;
            }

            var validShifts = new List<(TimeOnly Open, TimeOnly Close)>();

            foreach (var shift in day.Shifts)
            {
                if (shift is null)
                {
                    errors.Add($"Hay un turno inválido en el día {day.DayOfWeek}.");
                    continue;
                }

                var validOpen = TimeOnly.TryParseExact(
                    shift.OpenTime,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var openTime);

                var validClose = TimeOnly.TryParseExact(
                    shift.CloseTime,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var closeTime);

                if (!validOpen || !validClose)
                {
                    errors.Add("Los horarios deben tener el formato HH:mm.");
                    continue;
                }

                if (openTime >= closeTime)
                {
                    errors.Add("La hora de apertura debe ser anterior a la de cierre.");
                    continue;
                }

                validShifts.Add((openTime, closeTime));
            }

            for (var i = 0; i < validShifts.Count; i++)
            {
                for (var j = i + 1; j < validShifts.Count; j++)
                {
                    var first = validShifts[i];
                    var second = validShifts[j];

                    if (first.Open < second.Close && second.Open < first.Close)
                        errors.Add($"Hay horarios superpuestos en el día {day.DayOfWeek}.");
                }
            }
        }

        return errors;
    }

    private static bool IsValidIanaTimeZone(string? timezone)
    {
        if (string.IsNullOrWhiteSpace(timezone))
            return false;

        try
        {
            var zone = timezone.Trim();

            if (zone != "UTC" && !zone.Contains('/'))
                return false;

            _ = TimeZoneInfo.FindSystemTimeZoneById(zone);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}
