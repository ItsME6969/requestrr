namespace Requestrr.WebApi.RequestrrBot.TvShows
{
    public class TvShowUserRequester
    {
        public string UserId { get; }
        public string Username { get; }
        public string AvatarUrl { get; }

        public TvShowUserRequester(string userId, string username, string avatarUrl = null)
        {
            UserId = userId;
            Username = username;
            AvatarUrl = avatarUrl;
        }
    }
}
