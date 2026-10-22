using Azure.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VotingApp.Core.Entities;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageCandidates
{
    public static class GetCandidates
    {
        public record Query : IRequest<List<Candidate>>;


        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Query, List<Candidate>>
        {
            public async Task<List<Candidate>> Handle (Query request, CancellationToken ct)
            {
                var candidates =  await db.Candidates
                    .AsNoTracking()
                    .OrderBy(c=> c.Name)
                    .ToListAsync(ct);

                logger.LogInformation("Retrieved {VoterCount} voters from the database", candidates.Count);
                return candidates;
            }
        }
    }
}
