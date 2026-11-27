// M04: endpoint validation filter — every DTO is validated by its IValidator<T> before the
// handler runs; failures share the single problem+json shape (A8). Validators are registered
// explicitly in Program (no assembly scanning magic, no extra package).

using DentalLab.Api.Errors;
using DentalLab.Api.Localization;
using DentalLab.Api.Middleware;
using DentalLab.Domain.Common;
using FluentValidation;

namespace DentalLab.Api.Identity;

public sealed class ValidationFilter<T> : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var dto = context.Arguments.OfType<T>().FirstOrDefault();
        if (dto is null) return await next(context);
        var validator = context.HttpContext.RequestServices.GetService<IValidator<T>>();
        if (validator is null) return await next(context);

        var outcome = await validator.ValidateAsync(dto, context.HttpContext.RequestAborted);
        if (!outcome.IsValid)
        {
            // Structured per-field errors (property → messages) + localized title.
            // Property names stay technical identifiers (they are the field map the
            // client uses); the message TEXT is localized to the request language so a
            // Persian form never shows an English rule.
            var locale = ApiLocales.Resolve(context.HttpContext.Request);
            var fields = outcome.Errors
                .GroupBy(e => string.IsNullOrWhiteSpace(e.PropertyName) ? "_" : e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => ValidationMessages.Localize(e.ErrorMessage, locale)).Distinct().ToArray());
            return ProblemFactory.ValidationResult(
                fields,
                CorrelationIdMiddleware.GetCorrelationId(context.HttpContext),
                context.HttpContext);
        }
        return await next(context);
    }
}
