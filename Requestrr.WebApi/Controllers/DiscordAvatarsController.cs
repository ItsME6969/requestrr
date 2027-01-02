using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Requestrr.WebApi.RequestrrBot.History;

namespace Requestrr.WebApi.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("/api/discord-avatars")]
    public class DiscordAvatarsController : ControllerBase
    {
        private readonly DiscordAvatarCache _avatarCache;

        public DiscordAvatarsController(DiscordAvatarCache avatarCache)
        {
            _avatarCache = avatarCache;
        }

        [HttpGet("{userId}")]
        public IActionResult Get(string userId)
        {
            if (_avatarCache.TryOpenCachedAvatar(userId, out var stream, out var contentType))
                return File(stream, contentType);

            return Redirect(_avatarCache.GetFallbackUrl(userId));
        }
    }
}
