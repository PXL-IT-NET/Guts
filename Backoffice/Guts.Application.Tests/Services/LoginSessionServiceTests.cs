using Guts.Application.Services;
using Guts.Application.Tests.Builders;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Guts.Application.Repositories;
using Guts.Common;
using Guts.Domain.LoginSessionAggregate;

namespace Guts.Application.Tests.Services;

[TestFixture]
public class LoginSessionServiceTests
{
    private LoginSessionService _service;

    private Mock<ILoginSesssionRepository> _loginSessionRepositoryMock;

    [SetUp]
    public void Setup()
    {
        _loginSessionRepositoryMock = new Mock<ILoginSesssionRepository>();
        _service = new LoginSessionService(_loginSessionRepositoryMock.Object);
    }

    [Test]
    public void CreateSessionAsync_ShouldCreateANewSessionAndSaveIt()
    {
        //Arrange
        var ipAddress = "123.0.100.1";
        var generatedId = new Random().Next(1, int.MaxValue);

        _loginSessionRepositoryMock.Setup(repo => repo.AddAsync(It.IsAny<LoginSession>())).ReturnsAsync(
            (LoginSession session) =>
            {
                session.Id = generatedId;
                return session;
            });

        //Act
        var createdLoginSession = _service.CreateSessionAsync(ipAddress).Result;

        //Assert
        Assert.That(createdLoginSession, Is.Not.Null);
        Assert.That(createdLoginSession.Id, Is.EqualTo(generatedId));
        Assert.That(createdLoginSession.IpAddress, Is.EqualTo(ipAddress));
        Assert.That(createdLoginSession.IsCancelled, Is.False);
        Assert.That(createdLoginSession.LoginToken, Is.Null);
        Assert.That(createdLoginSession.PublicIdentifier, Has.Length.GreaterThanOrEqualTo(36)); //Should be a GUID
        Assert.That(createdLoginSession.SessionToken, Has.Length.GreaterThanOrEqualTo(36)); //Should be a GUID
        Assert.That(createdLoginSession.SessionToken, Is.Not.EqualTo(createdLoginSession.PublicIdentifier));
        Assert.That(createdLoginSession.CreateDateTime, Is.EqualTo(DateTime.UtcNow).Within(5).Seconds);

        _loginSessionRepositoryMock.Verify(repo => repo.AddAsync(It.Is((LoginSession s) => s.IpAddress == ipAddress)), Times.Once);
    }

    [Test]
    public void GetSessionAsync_WhenNoLoginTokenAttachedYet_ShouldReturnSessionWithoutDeletingIt()
    {
        //Arrange
        var ipAddress = "111.210.100.1";
        var publicIdentifier = Guid.NewGuid().ToString();
        var sessionToken = Guid.NewGuid().ToString();

        var existingSession = new LoginSessionBuilder().Build();

        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(existingSession);

        //Act
        var retrievedLoginSession = _service.GetSessionAsync(publicIdentifier, ipAddress, sessionToken).Result;

        //Assert
        Assert.That(retrievedLoginSession, Is.Not.Null);
        Assert.That(retrievedLoginSession, Is.EqualTo(existingSession));

        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(publicIdentifier, null, sessionToken), Times.Once);
        _loginSessionRepositoryMock.Verify(repo => repo.DeleteAsync(It.IsAny<LoginSession>()), Times.Never);
    }

    [Test]
    public void GetSessionAsync_WhenLoginTokenIsAttached_ShouldReturnTokenAndConsumeSession()
    {
        // Arrange
        var ipAddress = "111.210.100.1";
        var existingSession = new LoginSessionBuilder().WithLoginToken("secret-jwt-token").Build();
        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, null, existingSession.SessionToken))
            .ReturnsAsync(existingSession);

        // Act
        var retrievedSession = _service.GetSessionAsync(existingSession.PublicIdentifier, ipAddress, existingSession.SessionToken).Result;

        // Assert
        Assert.That(retrievedSession.LoginToken, Is.EqualTo("secret-jwt-token"));
        _loginSessionRepositoryMock.Verify(repo => repo.DeleteAsync(existingSession), Times.Once);
    }

    [Test]
    public void GetSessionAsync_WhenSessionIsExpired_ShouldDeleteSessionAndThrowDataNotFound()
    {
        // Arrange
        var ipAddress = "111.210.100.1";
        var expiredSession = new LoginSessionBuilder()
            .WithCreationDateTime(DateTime.UtcNow.AddMinutes(-15))
            .WithLoginToken("expired-jwt")
            .Build();
        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(expiredSession.PublicIdentifier, null, expiredSession.SessionToken))
            .ReturnsAsync(expiredSession);

        // Act & Assert
        Assert.That(
            async () => await _service.GetSessionAsync(expiredSession.PublicIdentifier, ipAddress, expiredSession.SessionToken),
            Throws.InstanceOf<DataNotFoundException>());
        _loginSessionRepositoryMock.Verify(repo => repo.DeleteAsync(expiredSession), Times.Once);
    }

    [Test]
    public void CancelSessionAsync_ShouldFindTheSessionAndMarkItAsCancelled()
    {
        //Arrange
        var ipAddress = "111.210.100.1";
        var publicIdentifier = Guid.NewGuid().ToString();

        var existingSession = new LoginSessionBuilder().WithIsCancelled(false).Build();

        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(existingSession);

        //Act
        _service.CancelSessionAsync(publicIdentifier, ipAddress).Wait();

        //Assert
        Assert.That(existingSession.IsCancelled, Is.True);

        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(publicIdentifier, null, null), Times.Once);
        _loginSessionRepositoryMock.Verify(repo => repo.UpdateAsync(existingSession), Times.Once);
    }

    [Test]
    public void CancelSessionAsync_ShouldLetTheExceptionBubbleUpIfTheSessionCannotBeFound()
    {
        //Arrange
        var ipAddress = "111.210.100.1";
        var publicIdentifier = Guid.NewGuid().ToString();

        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Throws<DataNotFoundException>();

        //Act
        Assert.That(() => _service.CancelSessionAsync(publicIdentifier, ipAddress), Throws.InstanceOf<DataNotFoundException>());

        //Assert
        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(publicIdentifier, null, null), Times.Once);
        _loginSessionRepositoryMock.Verify(repo => repo.UpdateAsync(It.IsAny<LoginSession>()), Times.Never);
    }

    [Test]
    public void CleanUpOldSessionsAsync_ShouldFindAllExpiredSessionsAndDeleteThemInBulk()
    {
        //Arrange
        var utcNow = DateTime.UtcNow;
        List<LoginSession> allSessions =
        [
            new LoginSessionBuilder().WithCreationDateTime(utcNow.AddHours(-25)).Build(),
            new LoginSessionBuilder().WithCreationDateTime(utcNow.AddMinutes(-15)).Build(),
            new LoginSessionBuilder().WithCreationDateTime(utcNow.AddMinutes(-5)).Build(),
            new LoginSessionBuilder().WithCreationDateTime(utcNow).Build()
        ];

        var sessionsThatShouldBeDeleted =
            allSessions.Where(s => s.CreateDateTime <= utcNow.Subtract(LoginSession.DefaultExpirationTimeout)).ToList();

        _loginSessionRepositoryMock.Setup(repo => repo.GetAllAsync()).ReturnsAsync(allSessions);

        //Act
        _service.CleanUpOldSessionsAsync().Wait();

        //Assert
        _loginSessionRepositoryMock.Verify(repo => repo.GetAllAsync(), Times.Once);
        _loginSessionRepositoryMock.Verify(
            repo => repo.DeleteBulkAsync(It.Is((IEnumerable<LoginSession> sessions) =>
                sessions.Count() == sessionsThatShouldBeDeleted.Count &&
                sessions.All(s => sessionsThatShouldBeDeleted.Contains(s)))), Times.Once);
    }

    [Test]
    public void SetLoginTokenForSessionAsync_WhenIpMatchNotEnforced_ShouldAttachTokenEvenFromDifferentIp()
    {
        //Arrange
        var loginToken = Guid.NewGuid().ToString();
        var existingSession = new LoginSessionBuilder().Build();
        var differentIp = "198.51.100.99";

        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(existingSession);

        //Act
        _service.SetLoginTokenForSessionAsync(existingSession.PublicIdentifier, differentIp, loginToken).Wait();

        //Assert
        Assert.That(existingSession.LoginToken, Is.EqualTo(loginToken));

        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, null, null), Times.Once);
        _loginSessionRepositoryMock.Verify(repo => repo.UpdateAsync(existingSession), Times.Once);
    }

    [Test]
    public void WhenIpMatchEnforced_ShouldPassClientIpToRepositoryAndRejectMismatchedIp()
    {
        // Arrange
        var strictService = new LoginSessionService(_loginSessionRepositoryMock.Object, enforceClientIpMatch: true);
        var existingSession = new LoginSessionBuilder().Build();
        var loginToken = Guid.NewGuid().ToString();

        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, existingSession.IpAddress, existingSession.SessionToken))
            .ReturnsAsync(existingSession);
        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, existingSession.IpAddress, null))
            .ReturnsAsync(existingSession);

        // Act
        var retrieved = strictService.GetSessionAsync(existingSession.PublicIdentifier, existingSession.IpAddress, existingSession.SessionToken).Result;
        strictService.SetLoginTokenForSessionAsync(existingSession.PublicIdentifier, existingSession.IpAddress, loginToken).Wait();
        strictService.CancelSessionAsync(existingSession.PublicIdentifier, existingSession.IpAddress).Wait();

        // Assert
        Assert.That(retrieved, Is.SameAs(existingSession));
        Assert.That(existingSession.LoginToken, Is.EqualTo(loginToken));
        Assert.That(existingSession.IsCancelled, Is.True);

        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, existingSession.IpAddress, existingSession.SessionToken), Times.Once);
        _loginSessionRepositoryMock.Verify(repo => repo.GetSingleAsync(existingSession.PublicIdentifier, existingSession.IpAddress, null), Times.Exactly(2));

        // Mismatched IP on domain entity must throw ContractException when strict mode is enabled
        var freshSession = new LoginSessionBuilder().Build();
        _loginSessionRepositoryMock
            .Setup(repo => repo.GetSingleAsync(freshSession.PublicIdentifier, "203.0.113.5", null))
            .ReturnsAsync(freshSession);
        Assert.That(
            async () => await strictService.SetLoginTokenForSessionAsync(freshSession.PublicIdentifier, "203.0.113.5", "tok"),
            Throws.InstanceOf<ContractException>());
    }

}