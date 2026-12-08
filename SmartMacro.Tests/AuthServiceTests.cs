using System.IdentityModel.Tokens.Jwt;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Moq;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;
using SmartMacro.Api.Exceptions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests;

/// <summary>
/// Unit tests cho AuthService.
/// Sử dụng Moq để giả lập IUserService và IConfiguration.
/// </summary>
public class AuthServiceTests
{
    private readonly Mock<IUserService> _userServiceMock;
    private readonly IConfiguration _configuration;
    private readonly SmartMacroDbContext _dbContext;
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _userServiceMock = new Mock<IUserService>();

        // Setup in-memory configuration for JWT settings
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"Jwt:Key", "TestOnly_DummyJwtSigningKey_AtLeast32BytesLong!"},
            {"Jwt:Issuer", "SmartMacroApiTest"},
            {"Jwt:Audience", "SmartMacroClientTest"},
            {"Jwt:ExpireDays", "1"}
        };
        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var dbOptions = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseInMemoryDatabase(databaseName: "SmartMacroTestDb_" + Guid.NewGuid().ToString())
            .Options;
        _dbContext = new SmartMacroDbContext(dbOptions);

        // 03:00 UTC ngày 08/12/2026 = 10:00 giờ Việt Nam, tức IAppClock.Today = 2026-12-08.
        var clock = new AppClock(new FakeTimeProvider(FixedUtcNow));
        _sut = new AuthService(_userServiceMock.Object, _configuration, _dbContext, clock);
    }

    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 8, 3, 0, 0, TimeSpan.Zero);

    private static RegisterRequestDto ValidRegisterRequest(
        string sex = "male",
        string activity = "moderate",
        string goal = "maintenance",
        DateOnly? dateOfBirth = null) => new()
    {
        Email = "profile@example.com",
        Password = "StrongPassword123!",
        FullName = "Profile User",
        DateOfBirth = dateOfBirth ?? new DateOnly(1995, 6, 15),
        BiologicalSex = sex,
        ActivityLevel = activity,
        GoalType = goal
    };

    /// <summary>Email chưa tồn tại; CreateUserAsync gán UserId và trả lại user để kiểm tra giá trị đã lưu.</summary>
    private void SetupNewEmail()
    {
        _userServiceMock.Setup(x => x.GetUserByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((User?)null);
        _userServiceMock.Setup(x => x.CreateUserAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) =>
            {
                u.UserId = 1;
                return u;
            });
    }

    // ── F4: whitelist hồ sơ khi đăng ký ─────────────────────────────────────────

    [Theory]
    [InlineData("male", "sedentary", "cutting")]
    [InlineData("female", "light", "maintenance")]
    [InlineData("male", "moderate", "bulking")]
    [InlineData("female", "heavy", "cutting")]
    [InlineData("male", "athlete", "maintenance")]
    public async Task Register_AllowedProfileValues_CreatesUserWithThoseValues(string sex, string activity, string goal)
    {
        SetupNewEmail();

        await _sut.RegisterAsync(ValidRegisterRequest(sex, activity, goal));

        _userServiceMock.Verify(x => x.CreateUserAsync(It.Is<User>(u =>
            u.BiologicalSex == sex && u.ActivityLevel == activity && u.GoalType == goal)), Times.Once);
    }

    [Theory]
    [InlineData("string", "moderate", "maintenance", "Giới tính")]
    [InlineData("male", "string", "maintenance", "Mức vận động")]
    [InlineData("male", "moderate", "string", "Mục tiêu")]
    [InlineData("male", "active", "maintenance", "Mức vận động")]
    [InlineData("male", "moderate", "maintain", "Mục tiêu")]
    [InlineData("", "moderate", "maintenance", "Giới tính")]
    public async Task Register_ProfileValueOutsideWhitelist_ThrowsArgumentExceptionAndDoesNotCreateUser(
        string sex, string activity, string goal, string expectedField)
    {
        SetupNewEmail();

        var act = () => _sut.RegisterAsync(ValidRegisterRequest(sex, activity, goal));

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain(expectedField);
        _userServiceMock.Verify(x => x.CreateUserAsync(It.IsAny<User>()), Times.Never);
        _dbContext.RefreshTokens.Should().BeEmpty();
    }

    [Fact]
    public async Task Register_ProfileValues_AreTrimmedAndLowercasedBeforeSaving()
    {
        SetupNewEmail();

        await _sut.RegisterAsync(ValidRegisterRequest(" Male ", "MODERATE", " Cutting"));

        _userServiceMock.Verify(x => x.CreateUserAsync(It.Is<User>(u =>
            u.BiologicalSex == "male" && u.ActivityLevel == "moderate" && u.GoalType == "cutting")), Times.Once);
    }

    [Fact]
    public async Task Register_NullBiologicalSex_ThrowsArgumentException()
    {
        SetupNewEmail();
        var request = ValidRegisterRequest();
        request.BiologicalSex = null!;

        var act = () => _sut.RegisterAsync(request);

        await act.Should().ThrowAsync<ArgumentException>();
        _userServiceMock.Verify(x => x.CreateUserAsync(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData(1900, 1, 1)]   // mốc dưới, được nhận
    [InlineData(2026, 12, 8)]  // hôm nay theo giờ Việt Nam, được nhận
    public async Task Register_DateOfBirthOnBoundary_IsAccepted(int year, int month, int day)
    {
        SetupNewEmail();

        await _sut.RegisterAsync(ValidRegisterRequest(dateOfBirth: new DateOnly(year, month, day)));

        _userServiceMock.Verify(x => x.CreateUserAsync(It.IsAny<User>()), Times.Once);
    }

    [Theory]
    [InlineData(2026, 12, 9)]   // ngày mai theo giờ Việt Nam
    [InlineData(1899, 12, 31)]  // trước mốc 1900-01-01
    [InlineData(1, 1, 1)]       // DateOnly mặc định khi client bỏ trống trường
    public async Task Register_DateOfBirthOutOfRange_ThrowsArgumentException(int year, int month, int day)
    {
        SetupNewEmail();

        var act = () => _sut.RegisterAsync(ValidRegisterRequest(dateOfBirth: new DateOnly(year, month, day)));

        (await act.Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("Ngày sinh");
        _userServiceMock.Verify(x => x.CreateUserAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Register_TodayIsVietnamDate_TomorrowUtcBoundaryIsRejected()
    {
        // 18:00 UTC ngày 08/12 = 01:00 ngày 09/12 giờ Việt Nam: ngày 09/12 hợp lệ, 10/12 thì không.
        var clock = new AppClock(new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero)));
        var sut = new AuthService(_userServiceMock.Object, _configuration, _dbContext, clock);
        SetupNewEmail();

        await sut.RegisterAsync(ValidRegisterRequest(dateOfBirth: new DateOnly(2026, 12, 9)));
        var act = () => sut.RegisterAsync(ValidRegisterRequest(dateOfBirth: new DateOnly(2026, 12, 10)));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Register_ValidData_CreatesUserSuccessfully()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = "test@example.com",
            Password = "StrongPassword123!",
            FullName = "Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        };

        // Giả lập email chưa tồn tại (trả về null)
        _userServiceMock.Setup(x => x.GetUserByEmailAsync(request.Email))
            .ReturnsAsync((User?)null);

        // Giả lập hàm CreateUserAsync trả về đối tượng User sau khi lưu (có UserId)
        _userServiceMock.Setup(x => x.CreateUserAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) => 
            {
                u.UserId = 1;
                return u;
            });

        // Act
        var response = await _sut.RegisterAsync(request);

        // Assert
        response.Should().NotBeNull();
        response.UserId.Should().Be(1);
        response.Email.Should().Be(request.Email);
        response.FullName.Should().Be(request.FullName);
        response.AccessToken.Should().NotBeNullOrEmpty("vì JWT token phải được sinh ra sau khi đăng ký thành công");
        response.RefreshToken.Should().NotBeNullOrEmpty("vì Refresh token phải được sinh ra");

        // Xác minh rằng hàm CreateUserAsync đã được gọi 1 lần
        _userServiceMock.Verify(x => x.CreateUserAsync(It.Is<User>(u => 
            u.Email == request.Email && 
            u.FullName == request.FullName &&
            !string.IsNullOrEmpty(u.PasswordHash) // Password đã được hash
        )), Times.Once);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsJwtToken()
    {
        // Arrange
        var request = new LoginRequestDto
        {
            Email = "test@example.com",
            Password = "StrongPassword123!"
        };

        // Giả lập User đã được lưu trong DB với password hash hợp lệ
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var existingUser = new User
        {
            UserId = 1,
            Email = request.Email,
            FullName = "Test User",
            PasswordHash = passwordHash,
            Status = "active"
        };

        _userServiceMock.Setup(x => x.GetUserByEmailAsync(request.Email))
            .ReturnsAsync(existingUser);

        // Act
        var response = await _sut.LoginAsync(request);

        // Assert
        response.Should().NotBeNull();
        response.UserId.Should().Be(existingUser.UserId);
        response.Email.Should().Be(existingUser.Email);
        response.AccessToken.Should().NotBeNullOrEmpty("vì đăng nhập thành công phải sinh ra token hợp lệ");
        response.RefreshToken.Should().NotBeNullOrEmpty("vì Refresh token phải được sinh ra");

        // Parse token để kiểm tra sơ bộ
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(response.AccessToken);
        jwtToken.Issuer.Should().Be("SmartMacroApiTest");
        jwtToken.Audiences.Should().Contain("SmartMacroClientTest");
    }

    [Fact]
    public async Task Register_EmailAlreadyExists_ThrowsException()
    {
        // Arrange
        var request = new RegisterRequestDto
        {
            Email = "exist@example.com",
            Password = "password123"
        };

        _userServiceMock.Setup(x => x.GetUserByEmailAsync(request.Email))
            .ReturnsAsync(new User { Email = request.Email }); // Giả lập user đã tồn tại

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ConflictException>(() => _sut.RegisterAsync(request));
        exception.Message.Should().Be("Email đã được sử dụng.");
    }

    [Fact]
    public async Task Login_InvalidPassword_ThrowsException()
    {
        // Arrange
        var request = new LoginRequestDto
        {
            Email = "test@example.com",
            Password = "WrongPassword!"
        };

        var correctHash = BCrypt.Net.BCrypt.HashPassword("CorrectPassword!");
        var existingUser = new User
        {
            UserId = 1,
            Email = request.Email,
            PasswordHash = correctHash
        };

        _userServiceMock.Setup(x => x.GetUserByEmailAsync(request.Email))
            .ReturnsAsync(existingUser);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.LoginAsync(request));
        exception.Message.Should().Be("Email hoặc mật khẩu không đúng.");
    }
}
