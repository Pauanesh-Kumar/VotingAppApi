using MediatR;
using Microsoft.EntityFrameworkCore;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageVoters
{
    public static class DeleteVoter
    {

        public record Command(int id) : IRequest<Unit>;
        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command, Unit>
        {
            public async Task<Unit> Handle(Command request, CancellationToken ct)
            {
                var hasVotes = await db.Votes.AnyAsync(v => v.VoterId == request.id, ct);

                if (hasVotes)
                {
                    logger.LogWarning("Attempted to delete voter with ID {VoterId} that has existing votes", request.id);
                    throw new InvalidOperationException("Cannot delete a voter who has already voted.");
                }

                var voter = await db.Voters.FindAsync(request.id, ct);

                if (voter == null)
                {
                    logger.LogWarning("Voter with ID {VoterId} not found for deletion", request.id);
                    throw new KeyNotFoundException($"Voter with ID {request.id} not found.");
                }

                db.Voters.Remove(voter);
                await db.SaveChangesAsync(ct);

                logger.LogInformation("Deleted voter with ID {VoterId}", request.id);

                return Unit.Value;
            }
        }
    }
}
