using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnowledgeVineAPI.Controllers;

[ApiController, Route("portal/legal")]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalLegalController : ControllerBase
{
    [HttpGet("{id}")]
    public IActionResult Document(string id) => PortalLegalDocuments.Find(id) is { } document
        ? Ok(document) : NotFound(new { message = "This document is unavailable. Please contact the school." });
}
