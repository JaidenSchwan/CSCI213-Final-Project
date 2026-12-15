using System.Net;
using System.Net.Mail;
using System.Text;
using Final_Project.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace Final_Project.Services;

internal sealed class PasswordResetMail(
    IConfiguration configuration,
    UserManager<ApplicationUser> users,
    ILogger<PasswordResetMail> logger)
{
    public bool IsConfigured =>
        Uri.TryCreate(configuration["GreenLawn:PublicBaseUrl"], UriKind.Absolute, out var url) &&
        url.Scheme == Uri.UriSchemeHttps &&
        !string.IsNullOrWhiteSpace(configuration["GreenLawn:Smtp:Host"]) &&
        MailAddress.TryCreate(configuration["GreenLawn:Smtp:From"], out _);

    public async Task SendAsync(string email)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user?.Email is null || user.IsDisabled)
        {
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var baseUrl = configuration["GreenLawn:PublicBaseUrl"]!.TrimEnd('/');
        var resetUrl = QueryHelpers.AddQueryString($"{baseUrl}/account/reset-password",
            new Dictionary<string, string?> { ["userId"] = user.Id, ["code"] = encodedToken });

        using var message = new MailMessage(configuration["GreenLawn:Smtp:From"]!, user.Email)
        {
            Subject = "Reset your GreenLawn Care password",
            Body = $"Use this link to reset your password: {resetUrl}\n\nIf you did not request a reset, you can ignore this email."
        };
        using var smtp = new SmtpClient(configuration["GreenLawn:Smtp:Host"]!,
            configuration.GetValue("GreenLawn:Smtp:Port", 587))
        {
            EnableSsl = true
        };
        var username = configuration["GreenLawn:Smtp:Username"];
        if (!string.IsNullOrWhiteSpace(username))
        {
            smtp.Credentials = new NetworkCredential(username, configuration["GreenLawn:Smtp:Password"]);
        }

        try
        {
            await smtp.SendMailAsync(message);
        }
        catch (SmtpException)
        {
            logger.LogWarning("GreenLawn password reset email delivery failed.");
        }
    }
}
