using TryCatchers.Application.BusinessSettings.DTOs;
using TryCatchers.Application.BusinessSettings.Validators;
using Xunit;

namespace TryCatchersApi.Tests.BusinessSettings;

public class BusinessSettingsValidatorTests
{
    private static UpdateBusinessSettingsRequest CreateValidRequest()
    {
        return new UpdateBusinessSettingsRequest
        {
            BusinessName = "Consultorio de prueba",
            Timezone = "America/Argentina/Buenos_Aires",
            MinCancellationHours = 24,
            Schedule = Enumerable.Range(0, 7)
                .Select(day => new BusinessDayScheduleRequest
                {
                    DayOfWeek = day,
                    IsOpen = day >= 1 && day <= 5,
                    Shifts = day >= 1 && day <= 5
                        ? [
                            new BusinessShiftRequest
                            {
                                OpenTime = "09:00",
                                CloseTime = "13:00"
                            }
                          ]
                        : []
                })
                .ToList()
        };
    }

    [Fact]
    public void Validate_ValidRequest_ReturnsNoErrors()
    {
        var request = CreateValidRequest();

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_EmptyBusinessName_ReturnsError()
    {
        var request = CreateValidRequest();
        request.BusinessName = "";

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Contains(errors, error => error.Contains("nombre"));
    }

    [Fact]
    public void Validate_NegativeCancellationHours_ReturnsError()
    {
        var request = CreateValidRequest();
        request.MinCancellationHours = -1;

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Contains(errors, error => error.Contains("negativas"));
    }

    [Fact]
    public void Validate_DuplicateDays_ReturnsError()
    {
        var request = CreateValidRequest();
        request.Schedule[6].DayOfWeek = 5;

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Contains(errors, error => error.Contains("repetidos"));
    }

    [Fact]
    public void Validate_OverlappingShifts_ReturnsError()
    {
        var request = CreateValidRequest();

        request.Schedule[1].Shifts =
        [
            new BusinessShiftRequest { OpenTime = "09:00", CloseTime = "12:00" },
            new BusinessShiftRequest { OpenTime = "11:00", CloseTime = "14:00" }
        ];

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Contains(errors, error => error.Contains("superpuestos"));
    }

    [Fact]
    public void Validate_InvalidTimeFormat_ReturnsError()
    {
        var request = CreateValidRequest();
        request.Schedule[1].Shifts[0].OpenTime = "9 AM";

        var errors = BusinessSettingsValidator.Validate(request);

        Assert.Contains(errors, error => error.Contains("HH:mm"));
    }
} 