using System;

namespace Requestrr.WebApi.RequestrrBot.History
{
    public class RequestHistoryEntry
    {
        public long Id { get; set; }
        public DateTime RequestedAt { get; set; }
        public string MediaType { get; set; }
        public string MediaTitle { get; set; }
        public string MediaId { get; set; }
        public string ApplicationUrl { get; set; }
        public string Season { get; set; }
        public string UserId { get; set; }
        public string Username { get; set; }
        public string AvatarUrl { get; set; }
        public string Application { get; set; }
    }
}
