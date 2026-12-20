namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TraceIdStartupFilter : IStartupFilter
{
    internal const string HeaderName = "X-PetCare-Test-TraceId";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                // Header dành riêng cho test host để đối chiếu TraceId của cùng request.
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers[HeaderName] = context.TraceIdentifier;
                    return Task.CompletedTask;
                });

                return nextMiddleware(context);
            });

            next(app);
        };
    }
}
