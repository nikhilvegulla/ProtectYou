using ProtectYou.API.Extensions;
using ProtectYou.Application.Extensions;
using ProtectYou.Infrastructure.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddApiErrorHandling();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplicationHealthChecks();
builder.Services.AddDevelopmentUserContext(builder.Configuration);

var app = builder.Build();

app.UseApiErrorHandling();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapApplicationHealthChecks();

app.Run();

// Lets WebApplicationFactory<Program> in ProtectYou.API.Tests reference the generated entry point.
public partial class Program
{
}
