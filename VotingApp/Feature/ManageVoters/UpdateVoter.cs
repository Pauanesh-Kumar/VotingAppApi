using MediatR;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageVoters
{
    public static class UpdateVoter
    {
        public record Command(int Id,string voterName) : IRequest<Unit>;
        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command, Unit>
        {
            public async Task<Unit> Handle(Command request, CancellationToken ct)
            {
                var voter = await db.Voters.FindAsync(new object[] { request.Id }, ct);
                if (voter == null)
                {
                    logger.LogWarning("Voter with ID {VoterId} not found for update", request.Id);
                    throw new KeyNotFoundException($"Voter with ID {request.Id} not found.");
                }
                // Example update logic: Toggle the HasVoted status
                voter.HasVoted = false;
                voter.Name = request.voterName;
                db.Voters.Update(voter);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Updated voter with ID {VoterId}, new HasVoted status: {HasVoted}", request.Id, voter.HasVoted);
                return Unit.Value;
            }
        }
    }
}
