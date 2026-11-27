using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.Dtos;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Models;
using SubscriptionManager.Services;

namespace SubscriptionManager.Controllers;

[ApiController]
[Authorize]
[Route("api/subscriptions")]
public class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _service;

    public SubscriptionsController(ISubscriptionService service)
    {
        _service = service;
    }

    [HttpGet]
    public IActionResult GetAll([FromQuery] SubscriptionStatus? status)
    {
        return Ok(_service.GetAll(User.GetUserId(), status));
    }

    [HttpPost]
    public IActionResult Create(SubscriptionRequest request)
    {
        var created = _service.Create(User.GetUserId(), request);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:guid}")]
    public IActionResult Get(Guid id)
    {
        return Ok(_service.Get(User.GetUserId(), id));
    }

    [HttpPut("{id:guid}")]
    public IActionResult Update(Guid id, SubscriptionRequest request)
    {
        return Ok(_service.Update(User.GetUserId(), id, request));
    }

    [HttpPatch("{id:guid}/status")]
    public IActionResult ChangeStatus(Guid id, ChangeStatusRequest request)
    {
        return Ok(_service.ChangeStatus(User.GetUserId(), id, request.Status!.Value));
    }

    [HttpDelete("{id:guid}")]
    public IActionResult Delete(Guid id)
    {
        _service.Delete(User.GetUserId(), id);
        return NoContent();
    }
}
