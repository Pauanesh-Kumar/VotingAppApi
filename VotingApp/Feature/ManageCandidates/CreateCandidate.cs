using FluentValidation;
using MediatR;
using System.ComponentModel.DataAnnotations;
using VotingApp.Core.Entities;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageCandidate
{
    public static class CreateCandidate
    {
        public record Command(string Name):IRequest<int>;
        public class CommandValidator:AbstractValidator<Command>
        {
            public CommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        }
        public class Handler (VotingDbContext db, ILogger<Handler> logger): IRequestHandler<Command, int>
        {
            public async Task<int> Handle(Command request, CancellationToken ct)
            {
                var candidate = new Candidate { Name = request.Name, VoteCount = 0 };
                db.Candidates.Add(candidate);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Created new voter with ID {CandidateId} and Name {CandidateName}", candidate.Id, candidate.Name);
                return candidate.Id;
            }
        }
    }
}
