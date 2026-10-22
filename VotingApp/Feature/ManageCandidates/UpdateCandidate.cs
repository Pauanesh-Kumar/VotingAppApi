using MediatR;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageCandidates
{
    public static class UpdateCandidate
    {
        public record Command(int Id, string candidateName) : IRequest<Unit>;
        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command, Unit>
        {
            public async Task<Unit> Handle(Command request, CancellationToken ct)
            {
                var candidate = await db.Candidates.FindAsync(new object[] { request.Id }, ct);
                if (candidate == null)
                {
                    logger.LogWarning("Candidate with ID {CandidateId} not found for update", request.Id);
                    throw new KeyNotFoundException($"Candidate with ID {request.Id} not found.");
                }
                // Example update logic: Toggle the HasVoted status
                candidate.VoteCount = 0;
                candidate.Name = request.candidateName;
                db.Candidates.Update(candidate);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Updated candidate with ID {CandidateId}, new Vote Count : {VoteCount}", request.Id, candidate.VoteCount);
                return Unit.Value;
            }
        }

    }
}
