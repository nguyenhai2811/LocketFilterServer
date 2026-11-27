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
                var root = payload.TryGetProperty("data", out var dataProp) ? dataProp : payload;

                string? imageUrl = GetStringProp(root, "image_url") ?? GetStringProp(root, "imageUrl");
                string filterId = GetStringProp(root, "filter_id") ?? GetStringProp(root, "prompt") ?? "default";
                string filterType = GetStringProp(root, "filter_type") ?? "normal";

                Console.WriteLine($"[Locket Request] filter_id={filterId}, type={filterType}, image_url={imageUrl}");

                if (string.IsNullOrWhiteSpace(imageUrl))
                {
                    return BadRequest(new { error = new { status = 400, message = "Missing image_url" } });
                }

                // Chuẩn hóa URL Firebase (bỏ :443 để HttpClient tải ổn định)
                var cleanImageUrl = imageUrl.Replace(":443/", "/");

                var client = _httpClientFactory.CreateClient();
                var photoBytes = await client.GetByteArrayAsync(cleanImageUrl);

                using var image = Image.Load<Rgba32>(photoBytes);
                image.Mutate(x => x.AutoOrient());

                // 1. Áp dụng bộ lọc màu/hiệu ứng theo filter_id
                ApplyFilterEffect(image, filterId);

                // 2. Nếu có file khung PNG trùng tên filter_id trong wwwroot/assets/frames/ thì ghép đè lên
                var safeFilterName = Path.GetFileName(filterId);
                var framePath = Path.Combine(_env.WebRootPath, "assets", "frames", $"{safeFilterName}.png");
                if (System.IO.File.Exists(framePath))
                {
                    using var frameImage = await Image.LoadAsync<Rgba32>(framePath);
                    frameImage.Mutate(x => x.Resize(image.Width, image.Height));
                    image.Mutate(x => x.DrawImage(frameImage, new Point(0, 0), 1f));
                }

                // 3. Lưu ảnh kết quả vào wwwroot/filtered/
                var outputDir = Path.Combine(_env.WebRootPath, "filtered");
                Directory.CreateDirectory(outputDir);
                CleanupOldFiles(outputDir);

                var fileName = $"{Guid.NewGuid():N}.jpg";
                var outputPath = Path.Combine(outputDir, fileName);
                await image.SaveAsJpegAsync(outputPath);

                var resultUrl = $"https://{Request.Host}/filtered/{fileName}";
                Console.WriteLine($"[Locket Success] Output URL: {resultUrl}");

                // Trả về chuẩn cấu trúc api.locketcamera.com (status = 200 kiểu số nguyên + cả snake_case & camelCase)
                return Ok(new
                {
                    result = new
                    {
                        status = 200,
                        success = true,
                        filter_id = filterId,
                        filterId = filterId,
                        filtered_image_url = resultUrl,
                        filteredImageUrl = resultUrl,
                        image_url = resultUrl,
                        imageUrl = resultUrl,
                        output_image_url = resultUrl,
                        outputImageUrl = resultUrl,
                        output_url = resultUrl,
                        outputUrl = resultUrl,
                        url = resultUrl,
                        data = new
                        {
                            filtered_image_url = resultUrl,
                            filteredImageUrl = resultUrl,
                            image_url = resultUrl,
                            imageUrl = resultUrl,
                            url = resultUrl
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error]: {ex}");
                return StatusCode(500, new { error = new { status = 500, message = ex.Message } });
            }
        }

        [HttpPost("{action}")]
        public IActionResult HandleOtherActions([FromBody] JsonElement payload)
        {
            return Ok(new
            {
                result = new
                {
                    status = 200,
                    success = true,
                    text = "Locket Gold VIP",
                    data = new { text = "Locket Gold VIP" }
                }
            });
        }

        private static void ApplyFilterEffect(Image<Rgba32> image, string filterId)
        {
            var id = filterId.ToLowerInvariant();

            if (id.Contains("aurora") || id.Contains("borealis"))
            {
                // Hiệu ứng cực quang: tông xanh ngọc/tím lạnh + tăng tương phản và độ rực màu
                image.Mutate(x => x.Hue(165f).Saturate(1.35f).Contrast(1.12f).Brightness(1.03f));
            }
            else if (id.Contains("bw") || id.Contains("noir") || id.Contains("mono") || id.Contains("black"))
            {
                // Đen trắng tương phản cao
                image.Mutate(x => x.BlackWhite().Contrast(1.18f));
            }
            else if (id.Contains("vintage") || id.Contains("retro") || id.Contains("film") || id.Contains("kodak"))
            {
                // Màu phim hoài cổ ấm áp
                image.Mutate(x => x.Sepia(0.35f).Contrast(1.08f).Brightness(1.02f));
            }
            else if (id.Contains("warm") || id.Contains("sunset") || id.Contains("golden"))
            {
                // Tông vàng nắng ấm
                image.Mutate(x => x.Hue(-15f).Saturate(1.25f).Brightness(1.05f));
            }
            else if (id.Contains("cool") || id.Contains("cyber") || id.Contains("neon"))
            {
                // Tông lạnh Cyberpunk
                image.Mutate(x => x.Hue(200f).Saturate(1.30f).Contrast(1.15f));
            }
            else
            {
                // Bộ lọc mặc định: làm nét màu và cân bằng sáng nhẹ
                image.Mutate(x => x.Contrast(1.08f).Saturate(1.12f).Brightness(1.02f));
            }
        }

        private static string? GetStringProp(JsonElement element, string propName)
        {
            return element.TryGetProperty(propName, out var prop) && prop.ValueKind == JsonValueKind.String
                ? prop.GetString()
                : null;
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
