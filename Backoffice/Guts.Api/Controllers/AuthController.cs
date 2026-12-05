using System;
using System.Net;
using System.Threading.Tasks;
using Guts.Api.Models;
using Guts.Application;
using Guts.Application.Captcha;
using Guts.Application.Communication;
using Guts.Application.Security;
using Guts.Application.Services;
using Guts.Domain.LoginSessionAggregate;
using Guts.Domain.RoleAggregate;
using Guts.Domain.UserAggregate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace Guts.Api.Controllers;

/// <summary>
/// Register and confirm users, authenticate users (bearer token).
/// </summary>
[Produces("application/json")]
[Route("api/Auth")]
public class AuthController(
    UserManager<User> userManager,
    ICaptchaValidator captchaValidator,
    IMailSender mailSender,
    ITokenAccessPassFactory tokenAccessPassFactory,
    ILoginSessionService loginSessionService,
    ILogger<AuthController> logger)
    : Controller
{
    internal const string LectorVerificationTokenPurpose = "LectorVerification";
    internal const string LectorVerificationResendTokenPurpose = "LectorVerificationResend";
    /// <summary>
    /// Registers a new user in the system.
    /// If successful, a confirmation email is send to the users email address, the user can prove he or she owns the email address.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> Register([FromBody] RegisterModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var email = model.Email.ToLower();
        var isPxlEmail = email.EndsWith("@pxl.be") || email.EndsWith("@student.pxl.be");
        if (!isPxlEmail)
        {
            return BadRequest("Only PXL email adresses are allowed.");
        }

        var validationResult = await captchaValidator.Validate(model.CaptchaToken, Request.HttpContext.Connection.RemoteIpAddress);
        if (!validationResult.Success)
        {
            return BadRequest("Could not verify captcha.");
        }

        var user = new User
        {
            UserName = model.Email,
            Email = model.Email,
            FirstName = model.FirstName,
            LastName = model.LastName
        };

        var result = await userManager.CreateAsync(user, model.Password);

        if (result.Succeeded)
        {
            var role = user.Email.ToLower().EndsWith("@pxl.be") ? Role.Constants.Lector : Role.Constants.Student;
            await userManager.AddToRoleAsync(user, role);
            await SendConfirmUserEmailMessage(user);
            return Ok();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.Code, error.Description);
        }
        return BadRequest(ModelState);
    }

    /// <summary>
    /// Confirms the email address of a registered user by providing the token that was send to the users email adres.
    /// </summary>
    [HttpPost("confirmemail")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user == null)
        {
            //don't reveal if the user does not exist
            return Ok();
        }

        var result = await userManager.ConfirmEmailAsync(user, model.Token);

        if (result.Succeeded)
        {
            return await CompleteEmailVerificationAsync(user);
        }

        AddIdentityErrorsToModelState(result);
        return BadRequest(ModelState);
    }

    /// <summary>
    /// Verifies a lector's @pxl.be email address using a verification token and unlocks annual access.
    /// </summary>
    [HttpPost("verifylector")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> VerifyLector([FromBody] VerifyLectorModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user == null)
        {
            //don't reveal if the user does not exist
            return Ok();
        }

        bool isValidToken = await userManager.VerifyUserTokenAsync(
            user,
            TokenOptions.DefaultProvider,
            LectorVerificationTokenPurpose,
            model.Token);

        if (!isValidToken)
        {
            ModelState.AddModelError("InvalidToken", "Invalid or expired verification token.");
            return BadRequest(ModelState);
        }

        user.EmailConfirmed = true;
        return await CompleteEmailVerificationAsync(user);
    }

    /// <summary>
    /// Re-sends the annual lector verification email using the signed resend token returned during locked login.
    /// </summary>
    [HttpPost("resend-lector-verification")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> ResendLectorVerification([FromBody] ResendLectorVerificationModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user == null)
        {
            return Ok();
        }

        bool isValidResendToken = await userManager.VerifyUserTokenAsync(
            user,
            TokenOptions.DefaultProvider,
            LectorVerificationResendTokenPurpose,
            model.ResendToken);

        if (!isValidResendToken)
        {
            ModelState.AddModelError("InvalidToken", "Invalid or expired resend token.");
            return BadRequest(ModelState);
        }

        var userRoles = await userManager.GetRolesAsync(user);
        if (LectorVerificationPolicy.IsLocked(user, userRoles, DateTime.UtcNow))
        {
            await SendLectorVerificationEmailAsync(user);
        }

        return Ok();
    }

    /// <summary>
    /// Sends an email to a user with a token (link) that can be used to reset the password of the user.
    /// </summary>
    [HttpPost("forgotpassword")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> SendForgotPasswordMail([FromBody] ForgotPasswordModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var validationResult = await captchaValidator.Validate(model.CaptchaToken, Request.HttpContext.Connection.RemoteIpAddress);
        if (!validationResult.Success)
        {
            return BadRequest("Could not verify captcha.");
        }

        var user = await userManager.FindByEmailAsync(model.Email);

        if (user == null)
        {
            //don't reveal if the user does not exist
            return Ok();
        }

        if (!user.EmailConfirmed)
        {
            //send a confirmation email, but don't reveal the email is not yet confirmed
            await SendConfirmUserEmailMessage(user);
            return Ok();
        }

        var resetPasswordToken = await userManager.GeneratePasswordResetTokenAsync(user);

        await mailSender.SendForgotPasswordMessageAsync(user, resetPasswordToken);

        return Ok();
    }

    /// <summary>
    /// Resets the password of a user using a token that was sent to the users email address.
    /// </summary>
    [HttpPost("resetpassword")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user == null)
        {
            //don't reveal if the user does not exist
            return Ok();
        }

        var result = await userManager.ResetPasswordAsync(user, model.Token, model.Password);

        if (result.Succeeded)
        {
            return await CompleteEmailVerificationAsync(user);
        }

        AddIdentityErrorsToModelState(result);
        return BadRequest(ModelState);
    }

    /// <summary>
    /// Changes the password of the authenticated user.
    /// </summary>
    [HttpPost("changepassword")]
    [Authorize]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        User user = await userManager.GetUserAsync(User);

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

        if (result.Succeeded)
        {
            return Ok();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.Code, error.Description);
        }

        return BadRequest(ModelState);
    }

    /// <summary>
    /// Request a (bearer) token that can be used to authenticate yourself in future requests.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType(typeof(TokenAccessPass), (int)HttpStatusCode.OK)]
    [ProducesResponseType(typeof(LectorVerificationRequiredModel), (int)HttpStatusCode.Forbidden)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> CreateToken([FromBody] LoginModel model)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await userManager.FindByNameAsync(model.Email);
        if (user == null)
        {
            logger.LogWarning("Cannot find user by name '{Email}'", model.Email);
            return Unauthorized();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            logger.LogWarning("Locked out user '{UserName}' attempted to log in", user.UserName);
            return Unauthorized();
        }

        var isPasswordValid = await userManager.CheckPasswordAsync(user, model.Password);
        if (!isPasswordValid)
        {
            await userManager.AccessFailedAsync(user);
            logger.LogWarning("Invalid password for user '{UserName}'", user.UserName);
            return Unauthorized();
        }

        if (await userManager.GetAccessFailedCountAsync(user) > 0)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        if (!user.EmailConfirmed)
        {
            logger.LogWarning("Email adress of user is not confirmed: '{Email}'", user.Email);
            await SendConfirmUserEmailMessage(user);

            ModelState.AddModelError("EmailNotConfirmed", $"Please confirm your email address. A confirmation mail has been sent to {user.Email}.");
            return BadRequest(ModelState);
        }

        var userRoles = await userManager.GetRolesAsync(user);
        if (LectorVerificationPolicy.IsLocked(user, userRoles, DateTime.UtcNow))
        {
            logger.LogWarning("Lector account '{Email}' requires annual verification.", user.Email);
            await SendLectorVerificationEmailAsync(user);
            var resendToken = await userManager.GenerateUserTokenAsync(
                user,
                TokenOptions.DefaultProvider,
                LectorVerificationResendTokenPurpose);

            return StatusCode(
                (int)HttpStatusCode.Forbidden,
                new LectorVerificationRequiredModel
                {
                    Code = "LectorVerificationRequired",
                    UserId = user.Id,
                    Email = user.Email,
                    ResendToken = resendToken,
                    Message = $"Annual lector verification is required. A confirmation mail has been sent to {user.Email}."
                });
        }

        var currentClaims = await userManager.GetClaimsAsync(user);
        var tokenAccessPass = tokenAccessPassFactory.Create(user, currentClaims, userRoles);

        if (!string.IsNullOrEmpty(model.LoginSessionPublicIdentifier))
        {
            var clientIp = HttpContext?.Connection?.RemoteIpAddress?.ToString();
            await loginSessionService.SetLoginTokenForSessionAsync(
                model.LoginSessionPublicIdentifier,
                clientIp,
                tokenAccessPass.Token);
        }

        return Ok(tokenAccessPass);
    }

    [HttpPost("loginsession")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType(typeof(LoginSession), (int)HttpStatusCode.OK)]
    public async Task<IActionResult> CreateLoginSession()
    {
        await loginSessionService.CleanUpOldSessionsAsync();
        var clientIp = HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "unknown";
        var session = await loginSessionService.CreateSessionAsync(clientIp);
        return Ok(session);
    }

    [HttpPost("loginsession/{publicIdentifier}")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.LoginSessionPollRateLimitPolicy)]
    [ProducesResponseType(typeof(LoginSession), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    public async Task<IActionResult> RetrieveLoginSession(string publicIdentifier, [FromBody] string secretToken)
    {
        var clientIp = HttpContext?.Connection?.RemoteIpAddress?.ToString();
        try
        {
            var session = await loginSessionService.GetSessionAsync(publicIdentifier, clientIp, secretToken);
            return Ok(session);
        }
        catch (DataNotFoundException)
        {
            return BadRequest();
        }
    }

    [HttpPatch("loginsession/{publicIdentifier}/cancel")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiConstants.AuthRateLimitPolicy)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    public async Task<IActionResult> CancelLoginSession(string publicIdentifier)
    {
        var clientIp = HttpContext?.Connection?.RemoteIpAddress?.ToString();

        try
        {
            await loginSessionService.CancelSessionAsync(publicIdentifier, clientIp);
            return Ok();
        }
        catch (DataNotFoundException)
        {
            return BadRequest();
        }
    }

    private async Task SendConfirmUserEmailMessage(User user)
    {
        var confirmationToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
        await mailSender.SendConfirmUserEmailMessageAsync(user, confirmationToken);
    }

    private async Task SendLectorVerificationEmailAsync(User user)
    {
        var verificationToken = await userManager.GenerateUserTokenAsync(
            user,
            TokenOptions.DefaultProvider,
            LectorVerificationTokenPurpose);
        await mailSender.SendLectorVerificationEmailMessageAsync(user, verificationToken);
    }

    private async Task<IActionResult> CompleteEmailVerificationAsync(User user)
    {
        user.MarkEmailVerified(DateTime.UtcNow);
        var updateResult = await userManager.UpdateAsync(user);
        if (updateResult.Succeeded)
        {
            return Ok();
        }

        AddIdentityErrorsToModelState(updateResult);
        return BadRequest(ModelState);
    }

    private void AddIdentityErrorsToModelState(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.Code, error.Description);
        }
    }

}