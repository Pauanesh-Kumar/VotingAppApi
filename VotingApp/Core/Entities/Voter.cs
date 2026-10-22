using System.ComponentModel.DataAnnotations;

namespace VotingApp.Core.Entities
{
    public class Voter
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool HasVoted { get; set; } = false;

        [Timestamp]
        public byte[]? RowVersion { get; set; }
    }
}
