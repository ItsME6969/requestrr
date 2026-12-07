namespace Requestrr.WebApi.RequestrrBot.Movies
{
    public class MovieUserRequester
    {
        public string UserId { get; }
        public string Username { get; }
        public string AvatarUrl { get; }

        public MovieUserRequester(string userId, string username, string avatarUrl = null)
        {
            UserId = userId;
            Username = username;
            AvatarUrl = avatarUrl;
        }
    }
}
