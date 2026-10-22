using MediatR;
using Microsoft.EntityFrameworkCore;
using VotingApp.Core.Entities;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageVoters
{
    public static class GetVoters
    {
        public record Query : IRequest<List<Voter>>;


        public class Handler(VotingDbContext db, ILogger<Handler> logger) : IRequestHandler<Query, List<Voter>>
        {
            public async Task<List<Voter>> Handle (Query request, CancellationToken ct)
            {
                var voters =  await db.Voters
                    .AsNoTracking()
                    .OrderBy(v=> v.Name)
                    .ToListAsync(ct);

                logger.LogInformation("Retrieved {VoterCount} voters from the database", voters.Count);
                return voters;
            }
        }
    }
}
