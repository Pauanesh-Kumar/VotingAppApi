namespace VotingApp.Core.Entities
{
    public class Vote
    {
        public int Id { get; set; }
        public int VoterId { get; set; }
        public int CandidateId { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
