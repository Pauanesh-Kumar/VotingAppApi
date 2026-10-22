using MediatR;
using Microsoft.EntityFrameworkCore;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageCandidate
{
    public static class DeleteCandidate
    {

        public record Command(int id) : IRequest<Unit>;
        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command, Unit>
        {
            public async Task<Unit> Handle(Command request, CancellationToken ct)
            {
                var hasVotes = await db.Votes.AnyAsync(v => v.CandidateId == request.id, ct);

                if (hasVotes)
                {
                    logger.LogWarning("Attempted to delete candidate with ID {CandidateId} that has existing votes", request.id);
                    throw new InvalidOperationException("Cannot delete a candidate with existing votes.");
                }

                var candidate = await db.Candidates.FindAsync(request.id, ct);

                if (candidate == null)
                {
                    logger.LogWarning("Candidate with ID {CandidateId} not found for deletion", request.id);
                    throw new KeyNotFoundException($"Candidate with ID {request.id} not found.");
                }

                db.Candidates.Remove(candidate);
                await db.SaveChangesAsync(ct);

                logger.LogInformation("Deleted candidate with ID {CandidateId}", request.id);

                return Unit.Value;
            }
        }
    }
}
