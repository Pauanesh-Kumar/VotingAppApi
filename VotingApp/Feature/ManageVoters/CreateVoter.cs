using FluentValidation;
using MediatR;
using System.ComponentModel.DataAnnotations;
using VotingApp.Core.Entities;
using VotingApp.Infrastructure.Data;

namespace VotingApp.Feature.ManageVoters
{
    public static class CreateVoter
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
                var voter = new Voter { Name = request.Name, HasVoted = false };
                db.Voters.Add(voter);
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Created new voter with ID {VoterId} and Name {VoterName}", voter.Id, voter.Name);
                return voter.Id;
            }
        }
    }
}
