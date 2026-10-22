using MediatR;
using VotingApp.Core.Entities;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.CastVote
{
    public static class CastVote
    {
        public record Command(int VoterId, int CandidateId) : IRequest<Unit>;

        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Command,Unit>
        {
            public async Task<Unit> Handle(Command request, CancellationToken ct)
            {
                var voter = await db.Voters.FindAsync([request.VoterId], ct);

                if (voter == null) throw new Exception("Voter does not exisrt!");
                if (voter.HasVoted) throw new Exception("Voter has already voted!");

                var candidate = await db.Candidates.FindAsync([request.CandidateId], ct);

                if (candidate == null) throw new Exception("Candidate does't exist!");

                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                try
                {
                    voter.HasVoted = true;
                    candidate.VoteCount++;

                    db.Votes.Add(new Vote { VoterId= request.VoterId, CandidateId = request.CandidateId });
                    await db.SaveChangesAsync(); //Concurrency check via rowversion
                    await transaction.CommitAsync();

                    logger.LogInformation("Vote has cased by Voter : {VoterId} to candidate : {CandidateId}.", request.VoterId, request.CandidateId);

                    return Unit.Value;
                }
                catch
                {
                   await transaction.RollbackAsync(ct);
                    throw;
                }
            }
        }
    }
}
