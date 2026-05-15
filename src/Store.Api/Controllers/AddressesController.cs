using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Customers.Dtos;
using Store.Application.Customers.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/addresses")]
public sealed class AddressesController : ControllerBase
{
    [HttpGet("zipcode/{zipcode}")]
    [AllowAnonymous]
    public async Task<ActionResult<AddressDto>> Lookup(
        string zipcode,
        [FromServices] IQueryHandler<FindAddressByZipCodeQuery, AddressDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new FindAddressByZipCodeQuery(zipcode), cancellationToken);
        return Ok(dto);
    }
}
