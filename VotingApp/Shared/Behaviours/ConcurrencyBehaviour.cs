using MediatR;
using Microsoft.EntityFrameworkCore;

namespace VotingApp.Shared.Behaviours
{
    public class ConcurrencyBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
    {
        private ILogger<ConcurrencyBehaviour<TRequest, TResponse>> _logger;
        public ConcurrencyBehaviour(ILogger<ConcurrencyBehaviour<TRequest, TResponse>> logger)
        {
            _logger = logger;
        }
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            // Here you can implement concurrency handling logic
            // For example, you might want to use a retry mechanism for database operations
            // For demonstration, we will just call the next delegate in the pipeline
            try
            {
                return await next();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Concurrency conflict detected while processing {RequestType}", typeof(TRequest).Name);
                throw new Exception("A concurrency conflict occurred. Please retry the operation.", ex);
            }
        }
    }
}
