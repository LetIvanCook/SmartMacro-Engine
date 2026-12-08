using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;

namespace SmartMacro.Tests.IntegrationTests;

public class AuthIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public AuthIntegrationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_ValidData_ReturnsOkAndCreatesUser()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = $"test{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseData = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        responseData.Should().NotBeNull();
        responseData!.AccessToken.Should().NotBeNullOrEmpty();
        responseData.Email.Should().Be(request.Email);
    }

    [Fact]
    public async Task Register_ExistingEmail_ReturnsConflict()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@example.com";
        var request = new RegisterRequestDto
        {
            Email = email,
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        await _client.PostAsJsonAsync("/api/auth/register", request);

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkAndAccessToken()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = $"test{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        await _client.PostAsJsonAsync("/api/auth/register", request);

        var loginRequest = new LoginRequestDto
        {
            Email = request.Email,
            Password = request.Password
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseData = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        responseData.Should().NotBeNull();
        responseData!.AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_InvalidPassword_ReturnsBadRequest()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@example.com";
        var request = new RegisterRequestDto
        {
            Email = email,
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        await _client.PostAsJsonAsync("/api/auth/register", request);

        var loginRequest = new LoginRequestDto
        {
            Email = email,
            Password = "WrongPassword!"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutAccessToken_ReturnsUnauthorized()
    {
        // Act
        var response = await _client.GetAsync("/api/food-categories");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithValidAccessToken_ReturnsOk()
    {
        // Arrange
        var email = $"test{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto
        {
            Email = email,
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        var authResponse = await _client.PostAsJsonAsync("/api/auth/register", registerRequest);
        var authData = await authResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/food-categories");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authData!.AccessToken);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_ValidToken_ReturnsNewTokens()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = $"test{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);
        var authData = await response.Content.ReadFromJsonAsync<AuthResponseDto>();

        var refreshRequest = new RefreshTokenRequestDto
        {
            RefreshToken = authData!.RefreshToken
        };

        // Act
        var refreshResponse = await _client.PostAsJsonAsync("/api/auth/refresh", refreshRequest);

        // Assert
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshData = await refreshResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        refreshData.Should().NotBeNull();
        refreshData!.AccessToken.Should().NotBeNullOrEmpty();
        refreshData.RefreshToken.Should().NotBeNullOrEmpty();
        refreshData.AccessToken.Should().NotBe(authData.AccessToken);
        refreshData.RefreshToken.Should().NotBe(authData.RefreshToken);
    }

    [Fact]
    public async Task Refresh_InvalidToken_ReturnsNotFound()
    {
        // Arrange
        var refreshRequest = new RefreshTokenRequestDto
        {
            RefreshToken = "invalid-token"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/refresh", refreshRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Logout_ValidToken_RevokesToken()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = $"test{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);
        var authData = await response.Content.ReadFromJsonAsync<AuthResponseDto>();

        var logoutRequest = new RefreshTokenRequestDto
        {
            RefreshToken = authData!.RefreshToken
        };

        var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout")
        {
            Content = JsonContent.Create(logoutRequest)
        };
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authData.AccessToken);

        // Act
        var logoutResponse = await _client.SendAsync(requestMessage);

        // Assert
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act 2: Thử refresh lại token đã bị revoke
        var refreshResponse = await _client.PostAsJsonAsync("/api/auth/refresh", logoutRequest);

        // Assert 2
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── F4: whitelist hồ sơ khi đăng ký ─────────────────────────────────────────

    [Theory]
    [InlineData("string", "moderate", "maintenance")]
    [InlineData("male", "string", "maintenance")]
    [InlineData("male", "moderate", "string")]
    public async Task Register_ProfileValueOutsideWhitelist_Returns400ProblemDetailsAndCreatesNoUser(
        string sex, string activity, string goal)
    {
        var email = $"whitelist{Guid.NewGuid()}@example.com";
        var invalid = new RegisterRequestDto
        {
            Email = email,
            Password = "Password123!",
            FullName = "Whitelist User",
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = sex,
            ActivityLevel = activity,
            GoalType = goal
        };

        var response = await _client.PostAsJsonAsync("/api/auth/register", invalid);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);
        problem.Title.Should().Be("Bad Request");
        problem.Detail.Should().Contain("không hợp lệ");

        // Không có dòng users nào được tạo: đăng ký lại cùng email với giá trị hợp lệ vẫn thành công.
        invalid.BiologicalSex = "male";
        invalid.ActivityLevel = "moderate";
        invalid.GoalType = "maintenance";
        var retry = await _client.PostAsJsonAsync("/api/auth/register", invalid);
        retry.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_MissingDateOfBirth_Returns400ProblemDetails()
    {
        // Thiếu trường dateOfBirth thì DateOnly nhận giá trị mặc định 0001-01-01, trước mốc 1900-01-01.
        var payload = new
        {
            email = $"nodob{Guid.NewGuid()}@example.com",
            password = "Password123!",
            fullName = "No Dob User",
            biologicalSex = "female",
            activityLevel = "light",
            goalType = "cutting"
        };

        var response = await _client.PostAsJsonAsync("/api/auth/register", payload);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Detail.Should().Contain("Ngày sinh");
    }

    [Fact]
    public async Task Register_AllWizardValues_ReturnsOk()
    {
        // Đúng các giá trị frontend gửi: chữ thường, thuộc tập của EnergyRuleConstants.
        var request = new RegisterRequestDto
        {
            Email = $"wizard{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Nguyễn Văn Wizard",
            DateOfBirth = new DateOnly(2000, 2, 29),
            BiologicalSex = "female",
            ActivityLevel = "athlete",
            GoalType = "bulking"
        };

        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
