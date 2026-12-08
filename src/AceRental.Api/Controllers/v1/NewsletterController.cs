using AceRental.Application.Newsletter.Command;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AceRental.Api.Controllers.v1
{
    [ApiController]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [Route("api/v1/newsletter")]
    public class NewsletterController : ControllerBase
    {
        public const string RateLimitPolicy = "newsletter";

        private readonly IMediator _mediator;

        public NewsletterController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpPost("subscribe")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]    //  validation
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> Subscribe([FromBody] SubscribeToNewsletterCommand command)
        {
            await _mediator.Send(command);
            return NoContent();
        }

        // POST et non GET : un lien reçu par e-mail ne doit pas désinscrire quand un robot le prévisualise.
        [HttpPost("unsubscribe")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeFromNewsletterCommand command)
        {
            await _mediator.Send(command);
            return NoContent();
        }
    }
}
