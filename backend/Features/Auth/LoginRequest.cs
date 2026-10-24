using System.ComponentModel.DataAnnotations;

namespace OfficeHelpdesk.Api.Features.Auth;

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(1024)] string Password);
