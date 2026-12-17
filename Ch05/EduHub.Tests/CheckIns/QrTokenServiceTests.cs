using EduHub.Application.CheckIns;
using EduHub.Infrastructure.Auth;
using EduHub.Tests.Support;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EduHub.Tests.CheckIns;

public class QrTokenServiceTests
{
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));

    private QrTokenService Build() =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["QrSettings:Secret"] = "bi-mat-dung-de-ky-qr-it-nhat-32-ky-tu-1234"
            }).Build(), _clock);

    [Fact]
    public void Validate_FreshToken_IsValidAndReturnsEventId()   // 6.7
    {
        var qr = Build();
        var eventId = Guid.NewGuid();

        var payload = qr.Generate(eventId);

        Assert.Equal(QrValidation.Valid, qr.Validate(payload.Payload, out var got));
        Assert.Equal(eventId, got);
    }

    [Fact]
    public void Validate_After15Minutes_IsExpired()   // 6.8
    {
        var qr = Build();
        var payload = qr.Generate(Guid.NewGuid());

        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        Assert.Equal(QrValidation.Expired, qr.Validate(payload.Payload, out _));
    }

    [Fact]
    public void Validate_TamperedBody_IsInvalid()   // 6.9
    {
        var qr = Build();
        var real = qr.Generate(Guid.NewGuid()).Payload;
        var other = qr.Generate(Guid.NewGuid()).Payload;

        // Ghép nội dung của QR này với chữ ký của QR khác => chữ ký không khớp
        var tampered = other.Split('.')[0] + "." + real.Split('.')[1];

        Assert.Equal(QrValidation.Invalid, qr.Validate(tampered, out _));
    }
}