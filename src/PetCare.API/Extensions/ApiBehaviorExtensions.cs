using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using PetCare.API.Common;

namespace PetCare.API.Extensions;

/// <summary>
/// Chuẩn hóa phản hồi lỗi ModelState của MVC.
/// </summary>
public static class ApiBehaviorExtensions
{
    public static IMvcBuilder ConfigureApiBehavior(this IMvcBuilder builder)
    {
        builder.AddMvcOptions(options =>
        {
            options.ModelMetadataDetailsProviders.Add(
                new SystemTextJsonValidationMetadataProvider());
        });

        builder.AddJsonOptions(options =>
        {
            // Ẩn thông báo ngoại lệ phát sinh khi giải mã JSON.
            options.AllowInputFormatterExceptionMessages = false;
        });

        return builder.ConfigureApiBehaviorOptions(options =>
        {
            // StatusCodePages sẽ xử lý các HTTP error chưa có body.
            options.SuppressMapClientErrors = true;
            options.InvalidModelStateResponseFactory = CreateValidationErrorResponse;
        });
    }

    private static IActionResult CreateValidationErrorResponse(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors
                    .Select(error => error.Exception is null &&
                                     !string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? error.ErrorMessage
                        : "The supplied value is invalid.")
                    .ToArray());

        var response = ApiResponse<object>.Fail(
            "One or more validation errors occurred.",
            "VALIDATION_ERROR",
            errors,
            context.HttpContext.TraceIdentifier);

        return new BadRequestObjectResult(response)
        {
            ContentTypes = { "application/json" }
        };
    }
}
