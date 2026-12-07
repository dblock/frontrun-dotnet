using Frontrun.Core;

namespace Frontrun.Tests;

public class Crc32Tests
{
    [Theory]
    [InlineData("", 0u)]
    [InlineData("hello", 0x3610A686u)]
    [InlineData("The quick brown fox jumps over the lazy dog", 0x414FA339u)]
    public void ComputesZlibChecksums(string text, uint expected) => Assert.Equal(expected, Crc32.Compute(text));
}
