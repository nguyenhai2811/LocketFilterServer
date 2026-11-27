using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace LocketFilterServer.Controllers
{
    [ApiController]
    [Route("")]
    public class FilterController : ControllerBase
    {
        [HttpPost("generateFilteredImage")]
        public IActionResult GenerateFilteredImage([FromBody] JsonElement payload)
        {
            try
            {
                // In toàn bộ dữ liệu Locket gửi lên ra Logs của Render để kiểm tra cấu trúc thực tế
                Console.WriteLine($"[Locket Payload]: {payload}");

                var root = payload.TryGetProperty("data", out var dataProp) ? dataProp : payload;

                string? imageUrl = null;
                if (root.TryGetProperty("image_url", out var img1)) imageUrl = img1.GetString();
                else if (root.TryGetProperty("imageUrl", out var img2)) imageUrl = img2.GetString();
                else if (root.TryGetProperty("image", out var img3)) imageUrl = img3.GetString();

                var resultUrl = imageUrl ?? "https://i.ibb.co/placeholder.png";

                return Ok(new
                {
                    success = true,
                    filtered_image_url = resultUrl,
                    result = new
                    {
                        success = true,
                        filtered_image_url = resultUrl,
                        url = resultUrl
                    }
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error]: {ex.Message}");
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
    }
}