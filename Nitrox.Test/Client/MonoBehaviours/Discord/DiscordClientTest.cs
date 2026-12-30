using System.Net;
using NitroxClient.MonoBehaviours.Discord;
using NitroxClient.MonoBehaviours.Gui.MainMenu.ServersList;

namespace Nitrox.Test.Client.MonoBehaviours.Discord;

[TestClass]
public class DiscordClientTest
{
    [TestMethod]
    [DataRow("127.0.0.1:11000", "127.0.0.1", 11000)]
    [DataRow("203.0.113.10:1", "203.0.113.10", 1)]
    [DataRow("192.168.1.42:65535", "192.168.1.42", 65535)]
    [DataRow("2001:db8::1:11000", "2001:db8::1", 11000)]
    [DataRow("2001:0db8:85a3:0000:0000:8a2e:0370:7334:11000", "2001:0db8:85a3:0000:0000:8a2e:0370:7334", 11000)]
    [DataRow("::1:11000", "::1", 11000)]
    [DataRow("example.com:11000", "example.com", 11000)]
    public void TryParseJoinSecret_ValidSecrets_ReturnsTrue(string secret, string expectedIp, int expectedPort)
    {
        // Act
        bool parsed = DiscordClient.TryParseJoinSecret(secret, out string? ip, out ushort port);

        // Assert
        parsed.Should().BeTrue();
        ip.Should().Be(expectedIp);
        port.Should().Be((ushort)expectedPort);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("203.0.113.10")]
    [DataRow(":11000")]
    [DataRow("   :11000")]
    [DataRow("203.0.113.10:")]
    [DataRow("2001:db8::1:")]
    [DataRow("192.168.1.42:abc")]
    [DataRow("2001:db8::1:abc")]
    [DataRow("203.0.113.10: 11000")]
    [DataRow("203.0.113.10:+11000")]
    [DataRow("127.0.0.1:0")]
    [DataRow("2001:db8::1:0")]
    [DataRow("192.168.1.42:-1")]
    [DataRow("203.0.113.10:65536")]
    [DataRow("2001:db8::1:65536")]
    [DataRow("203.0.113.10:999999999999")]
    public void TryParseJoinSecret_InvalidOrOutOfRangeSecrets_ReturnsFalse(string? secret)
    {
        // Act
        bool parsed = DiscordClient.TryParseJoinSecret(secret, out string? ip, out ushort port);

        // Assert
        parsed.Should().BeFalse();
        ip.Should().BeNull();
        port.Should().Be(0);
    }

    [TestMethod]
    [DataRow("127.0.0.1", 11000)]
    [DataRow("203.0.113.10", 1)]
    [DataRow("192.168.1.42", 65535)]
    [DataRow("::1", 11000)]
    [DataRow("2001:db8::1", 11000)]
    [DataRow("2001:0db8:85a3:0000:0000:8a2e:0370:7334", 65535)]
    public void ResolveIPEndPoint_ValidIpAndPort_ReturnsEndPoint(string ip, int port)
    {
        // Arrange
        IPAddress expectedAddress = IPAddress.Parse(ip);

        // Act
        IPEndPoint? endpoint = MainMenuServerButton.ResolveIPEndPoint(ip, port);

        // Assert
        endpoint.Should().NotBeNull();
        endpoint!.Address.Should().Be(expectedAddress);
        endpoint.Port.Should().Be(port);
    }

    [TestMethod]
    [DataRow("127.0.0.1", 0)]
    [DataRow("203.0.113.10", -1)]
    [DataRow("192.168.1.42", 65536)]
    [DataRow("2001:db8::1", 0)]
    [DataRow("2001:db8::1", 65536)]
    [DataRow("::1", int.MaxValue)]
    public void ResolveIPEndPoint_OutOfRangePort_ReturnsNull(string ip, int port)
    {
        // Act
        IPEndPoint? endpoint = MainMenuServerButton.ResolveIPEndPoint(ip, port);

        // Assert
        endpoint.Should().BeNull();
    }
}
