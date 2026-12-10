using Microsoft.AspNetCore.Mvc;
using TryCatchers.Api.Exceptions;
using TryCatchers.Api.Middleware;

namespace TryCatchers.Api.Configuration;

/// <summary>
/// Configures ProblemDetails and MVC validation error responses to match the standard API error envelope.
/// </summary>
public static class ErrorHandlingRegistration
{
    public static IServiceCollection AddApiErrorHandling(this IServiceCollection services)
    {
        services.AddSingleton<IProblemDetailsWriter, ApiErrorProblemDetailsWriter>();
        services.AddProblemDetails();

        services.PostConfigure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
                new BadRequestObjectResult(ApiErrorMapper.FromModelState(context.ModelState));
        });

        return services;
    }
}
