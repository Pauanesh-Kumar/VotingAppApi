using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;  // For OpenApiInfo
using Serilog;
using Serilog.Events;
using Swashbuckle.AspNetCore;  // For Swagger extensions
using VotingApp.Infrastructure.Data;
using VotingApp.Shared.Behaviours;
using VotingApp.Shared.Extensions;
using System.Reflection;  // For XML comments (optional)

var builder = WebApplication.CreateBuilder(args);

// 1. Serilog Structured Logging
builder.Host.UseSerilog((ctx, lc) => lc
    .MinimumLevel.Override("Microsoft.AspNetCore.Mvc.Infrastructure.DefaultActionDescriptorCollectionProvider", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.File("Logs/voting-.txt", rollingInterval: RollingInterval.Day)
    .ReadFrom.Configuration(ctx.Configuration));

// 2. Memory Cache (for future caching)
builder.Services.AddMemoryCache();

// CORS Policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

// 3. Database
builder.Services.AddDbContext<VotingDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DatabaseConnection")));

// 4. MediatR, Validation, Concurrency Pipeline
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<Program>());
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ConcurrencyBehaviour<,>));

// 5. Swagger / OpenAPI (Swashbuckle - Stable & Complete)
builder.Services.AddEndpointsApiExplorer();  // Discovers minimal API endpoints
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "VotingApp API",
        Version = "v1",
        Description = "A secure voting application API with CRUD operations and concurrency protection"
    });
    c.CustomSchemaIds(type => type.FullName?.Replace("+", ".") ?? type.Name);  // Use full name to avoid conflicts (e.g., "VotingApp.Feature.ManageCandidates.UpdateCandidate.Command")

    // Optional: Add XML comments for richer docs (enable in project file)
    //var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    //var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);
    //c.IncludeXmlComments(xmlPath);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();  // Serves /swagger/v1/swagger.json
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "VotingApp API V1");
        c.RoutePrefix = "swagger";  // UI at /swagger
    });
}

// Exception Handling Middleware
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        var err = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(err, "An unhandled exception occurred.");
        await context.Response.WriteAsJsonAsync(new { error = err?.Message ?? "Internal Server Error!" });
    });
});

// HTTPS Redirection
app.UseHttpsRedirection();
app.UseCors("AllowAll");

// Clean Endpoint Registration
app.MapVoterEndpoints();
app.MapCandidateEndpoints();
app.MapVoteEndpoints();

app.MapGet("/", context => {
    context.Response.Redirect("/swagger");
    return Task.CompletedTask;
});
// Test Endpoint (Add this to verify endpoints work – remove after testing)
app.MapGet("/test", () => "API is running correctly!").WithName("Test");




app.Run();