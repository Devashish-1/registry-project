using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Registry.API.Services;

namespace Registry.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly IChatService _chatService;

        public ChatController(IChatService chatService)
        {
            _chatService = chatService;
        }

        public class ChatRequest
        {
            public string Question { get; set; } = string.Empty;
        }

        [HttpPost]
        public async Task<IActionResult> AskQuestion([FromBody] ChatRequest request)
        {
            var answer = await _chatService.GetAnswerAsync(request.Question);
            return Ok(new { Answer = answer });
        }
    }
}
