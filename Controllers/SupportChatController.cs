using Microsoft.AspNetCore.Mvc;
using RazorDemo.Services;

namespace RazorDemo.Controllers;

[ApiController]
[Route("api/support-chat")]
public class SupportChatController : ControllerBase
{
    private readonly SupportChatService _supportChatService;

    public SupportChatController(SupportChatService supportChatService)
    {
        _supportChatService = supportChatService;
    }

    [HttpPost]
    public async Task<ActionResult<SupportChatReply>> PostAsync([FromBody] SupportChatRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new { message = "Nội dung câu hỏi không được để trống." });
        }

        var reply = await _supportChatService.GetReplyAsync(
            request.Message,
            HttpContext.Session.GetString("UserId") is not null,
            HttpContext.Session.GetString("Username"));

        return Ok(reply);
    }
}

public sealed class SupportChatRequest
{
    public string Message { get; set; } = string.Empty;
}