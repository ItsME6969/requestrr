namespace Requestrr.WebApi.RequestrrBot.Music
{
    public class MusicUserRequester
    {
        public string UserId { get; }
        public string Username { get; }
        public string AvatarUrl { get; }

        public MusicUserRequester(string userId, string username, string avatarUrl = null)
        {
            UserId = userId;
            Username = username;
            AvatarUrl = avatarUrl;
        }
    }
}
