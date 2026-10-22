using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using VotingApp.Feature.CastVote;
using VotingApp.Feature.ManageCandidate;
using VotingApp.Feature.ManageCandidates;
using VotingApp.Feature.ManageVoters;

namespace VotingApp.Shared.Extensions
{
    public static class EndpointExtessions
    {
        public static IEndpointRouteBuilder MapVoterEndpoints(this IEndpointRouteBuilder endpoints)
        {

            var group = endpoints.MapGroup("/api/voters").WithTags("Voters");

            group.MapGet("/", (IMediator mediator) => mediator.Send(new GetVoters.Query()));

            group.MapPost("/", async (CreateVoter.Command command, IMediator mediator) =>
            {
                var id = await mediator.Send(command);
                return Results.Created($"/api/voters/{id}", new { id });
            });

            group.MapDelete("/{id:int}", async (int id, IMediator mediator) =>
            {
                await mediator.Send(new DeleteVoter.Command(id));
                return Results.NoContent();
            });

            group.MapPut("/{id:int}", async (int id, UpdateVoter.Command command, IMediator mediator) =>
            {
                if (id != command.Id)
                {
                    return Results.BadRequest(new { Error = "ID in URL does not match ID in body." });
                }
                await mediator.Send(command with { Id = id });

                return Results.NoContent();
            });

            return endpoints;
        }
        public static IEndpointRouteBuilder MapCandidateEndpoints(this IEndpointRouteBuilder endpoints)
        {
            var group = endpoints.MapGroup("/api/candidates").WithTags("Candidates");

            group.MapGet("/", (IMediator mediator) => mediator.Send(new GetCandidates.Query()));

            group.MapPost("/", async (CreateCandidate.Command command, IMediator mediator) =>
            {
                var id = await mediator.Send(command);
                return Results.Created($"/api/candidates/{id}", new { id });
            });

            group.MapDelete("/{id:int}", async (int id, IMediator mediator) =>
            {
                await mediator.Send(new DeleteCandidate.Command(id));
                return Results.NoContent();
            });

            group.MapPut("/{id:int}", async (int id, UpdateCandidate.Command command, IMediator mediator) => {
                if (id != command.Id)
                {
                    return Results.BadRequest(new { Error = "ID in URL does not match ID in body." });
                }
                await mediator.Send(command with { Id = id });

                return Results.NoContent();
            });

            return endpoints;
        }
        public static IEndpointRouteBuilder MapVoteEndpoints(this IEndpointRouteBuilder endpoints)
        {
            endpoints.MapPost("/api/votes", async (CastVote.Command command, IMediator mediator) =>
            {
                var id = await mediator.Send(command);
                return Results.Ok(new { Message = "Vote cast successfully." });
            });
            return endpoints;
        }
    }
}
