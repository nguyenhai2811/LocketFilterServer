var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Tạo thư mục wwwroot/filtered để lưu tạm ảnh sau khi ghép khung
var outputDir = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "filtered");
Directory.CreateDirectory(outputDir);

app.UseStaticFiles();
app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

var port = Environment.GetEnvironmentVariable("PORT") ?? "8443";
app.Run($"http://0.0.0.0:{port}");
