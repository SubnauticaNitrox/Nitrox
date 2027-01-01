using System.Threading.Tasks;
using Mono.Nat;

namespace Nitrox.Model.Helper;

[TestClass]
public class NatHelperTest
{
    [TestMethod]
    public async Task AddPortMappingAsyncShouldReturnUnknownErrorWhenAlreadyCanceled()
    {
        CancellationToken canceled = new(true);

        NatHelper.ResultCodes result = await NatHelper.AddPortMappingAsync(11000, Protocol.Udp, "Nitrox", canceled);

        result.Should().Be(NatHelper.ResultCodes.UNKNOWN_ERROR);
    }
}
