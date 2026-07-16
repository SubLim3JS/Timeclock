using TimeKeeper.Core;

namespace TimeKeeper.Core.Tests;

public sealed class PinHasherTests
{
    [Fact]
    public void Hash_DoesNotStorePinAndCanBeVerified()
    {
        const string pin = "4826";
        var hash = PinHasher.Hash(pin);

        Assert.DoesNotContain(pin, hash);
        Assert.True(PinHasher.Verify(pin, hash));
        Assert.False(PinHasher.Verify("1111", hash));
    }
}
