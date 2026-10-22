using System.ComponentModel.DataAnnotations;

namespace VotingApp.Core.Entities
{
    public class Candidate
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int VoteCount { get; set; } = 0;

        [Timestamp]// Critical for concurrency on vote count
        public byte[]? RowVersion { get; set; }
    }
}
