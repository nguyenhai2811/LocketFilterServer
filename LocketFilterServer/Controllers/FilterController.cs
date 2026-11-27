using Microsoft.AspNetCore.Mvc;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System.Text.Json;

namespace LocketFilterServer.Controllers
{
    [ApiController]
    [Route("")]
    public class FilterController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IWebHostEnvironment _env;

        public FilterController(IHttpClientFactory httpClientFactory, IWebHostEnvironment env)
        {
            _httpClientFactory = httpClientFactory;
            _env = env;
        }

        [HttpGet("")]
        public IActionResult HealthCheck()
        {
            return Ok(new { status = "Live", message = "LocketFilterServer is running!" });
        }

        [HttpPost("generateFilteredImage")]
        public async Task<IActionResult> GenerateFilteredImage([FromBody] JsonElement payload)
        {
            try
            {
                Console.WriteLine($"[Locket Payload]: {payload}");

                // Tự động dò tìm tất cả URL có trong JSON Locket gửi lên
                var urls = new List<string>();
                ExtractUrls(payload, urls);

                // Tách link ảnh gốc (Firebase Storage) và link khung viền PNG (nếu có)
                string? photoUrl = urls.FirstOrDefault(u =>
                    u.Contains("firebasestorage.googleapis.com", StringComparison.OrdinalIgnoreCase) ||
                    u.Contains("storage.googleapis.com", StringComparison.OrdinalIgnoreCase))
                    ?? urls.FirstOrDefault(u => !u.EndsWith(".png", StringComparison.OrdinalIgnoreCase));

                string? frameUrl = urls.FirstOrDefault(u =>
                    u != photoUrl && (u.Contains(".png", StringComparison.OrdinalIgnoreCase) || u.Contains("frame", StringComparison.OrdinalIgnoreCase)));

                if (string.IsNullOrEmpty(photoUrl))
                {
                    return BadRequest(new { success = false, error = "Không tìm thấy link ảnh gốc trong payload" });
                }

                string finalOutputUrl = photoUrl;

                // Nếu Locket gửi kèm link khung PNG -> Tải cả 2 về và ghép chồng bằng ImageSharp
                if (!string.IsNullOrEmpty(frameUrl))
                {
                    var client = _httpClientFactory.CreateClient();
                    var photoBytes = await client.GetByteArrayAsync(photoUrl);
                    var frameBytes = await client.GetByteArrayAsync(frameUrl);

                    using var baseImage = Image.Load<Rgba32>(photoBytes);
                    using var frameImage = Image.Load<Rgba32>(frameBytes);

                    // Co giãn khung PNG khớp đúng kích thước ảnh chụp
                    frameImage.Mutate(x => x.Resize(baseImage.Width, baseImage.Height));
                    baseImage.Mutate(x => x.DrawImage(frameImage, new Point(0, 0), 1f));

                    var outputDir = Path.Combine(_env.ContentRootPath, "wwwroot", "filtered");
                    Directory.CreateDirectory(outputDir);
                    CleanupOldFiles(outputDir);

                    var fileName = $"{Guid.NewGuid():N}.jpg";
                    var filePath = Path.Combine(outputDir, fileName);
                    await baseImage.SaveAsJpegAsync(filePath);

                    finalOutputUrl = $"https://{Request.Host}/filtered/{fileName}";
                }

                // Trả về đầy đủ các key phổ biến để Locket nhận diện được ảnh kết quả
                return Ok(new
                {
                    success = true,
                    filtered_image_url = finalOutputUrl,
                    image_url = finalOutputUrl,
                    url = finalOutputUrl,
                    result = new
                    {
                        success = true,
                        filtered_image_url = finalOutputUrl,
                        image_url = finalOutputUrl,
                        url = finalOutputUrl
                    }
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error]: {ex}");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }

        [HttpPost("{action}")]
        public IActionResult HandleOtherActions([FromBody] JsonElement payload)
        {
            Console.WriteLine($"[Other Action]: {payload}");
            return Ok(new
            {
                success = true,
                result = new { success = true, text = "Locket Gold VIP" }
            });
        }

        private static void ExtractUrls(JsonElement element, List<string> urls)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    var str = element.GetString();
                    if (!string.IsNullOrWhiteSpace(str) &&
                        (str.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         str.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                    {
                        urls.Add(str);
                    }
                    break;
                case JsonValueKind.Object:
                    foreach (var prop in element.EnumerateObject())
                        ExtractUrls(prop.Value, urls);
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        ExtractUrls(item, urls);
                    break;
            }
        }

        private static void CleanupOldFiles(string folder)
        {
            try
            {
                foreach (var file in Directory.GetFiles(folder))
                {
                    if (System.IO.File.GetCreationTimeUtc(file) < DateTime.UtcNow.AddMinutes(-15))
                        System.IO.File.Delete(file);
                }
            }
            catch { }
        }
    }
}
