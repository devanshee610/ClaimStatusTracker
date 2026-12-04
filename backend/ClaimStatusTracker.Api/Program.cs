using ClaimStatusTracker.Api.Data;
using ClaimStatusTracker.Api.Services;
using ClaimStatusTracker.Api.VendorStub;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- 1. Register services (the "ingredients" the app can use) ----------

// MVC controllers: the classes that handle HTTP requests (ClaimsController, etc.)
builder.Services.AddControllers();

// Lets Swagger discover the controllers and their endpoints
builder.Services.AddEndpointsApiExplorer();

// Swagger: generates the OpenAPI document and the interactive Swagger UI
builder.Services.AddSwaggerGen();

// EF Core database context, using the SQLite provider.
// The connection string comes from appsettings.json ("ConnectionStrings:Default").
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// Business logic for claims. Scoped = one instance per HTTP request, which matches the DbContext lifetime.
builder.Services.AddScoped<ClaimService>();

// Outbox sending: the vendor client (behind an interface, so it can be swapped),
// the sender that does the work, and the background worker that runs it on a timer.
builder.Services.AddHttpClient<IMessagingVendorClient, HttpMessagingVendorClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["MessagingVendor:BaseUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddScoped<NotificationSender>();
builder.Services.AddHostedService<NotificationWorker>();

// The local vendor stub. Singleton = one shared instance, because the stub must remember
// idempotency keys and recent call times between requests.
// Starting values come from the "VendorStub" section of appsettings.json.
builder.Services.AddSingleton(new VendorStubState(
    builder.Configuration.GetSection("VendorStub").Get<VendorStubSettings>() ?? new VendorStubSettings()));

// CORS: lets the Angular dev server (http://localhost:4200) call this API.
// Browsers block cross-origin requests unless the server explicitly allows them.
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularDev", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              // Lets the Angular app read the correlation ID from the response.
              .WithExposedHeaders("X-Correlation-Id"));
});

var app = builder.Build();

// Create or update the database when the app starts. On the first run this creates claims.db
// and inserts the seed claims, so anyone running the app from the README gets the data
// without typing any EF commands. Fine for a single-instance local app; a production
// system would apply migrations in the deployment pipeline instead.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// ---------- 2. Configure the request pipeline (the order of "checkpoints") ----------
// Every HTTP request passes through these steps from top to bottom.

// Swagger is on in every environment so the panel can open it without extra setup.
app.UseSwagger();
app.UseSwaggerUI();

// Correlation ID: every request gets an ID (reused from the caller's X-Correlation-Id header if sent).
// It is returned in the response header and attached to every log line written during that request,
// so one request's logs can be found by searching for a single value.
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
    {
        correlationId = Guid.NewGuid().ToString("N");
    }

    context.Response.Headers["X-Correlation-Id"] = correlationId;

    using (app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
    {
        await next();
    }
});

app.UseCors("AngularDev");

app.UseAuthorization(); // no auth yet; placeholder so the pipeline is complete

// Connect the controller classes to their routes (e.g. /api/claims/...)
app.MapControllers();

app.Run();
