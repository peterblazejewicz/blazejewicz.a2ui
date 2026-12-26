using System;
using AGUI.Abstractions;

namespace Blazejewicz.AgUi.Protocol.Tests;

public sealed class ToolCallArgsAccumulatorTests
{
    [Fact]
    public void OnArgs_MultipleKeys_AccumulatesIndependently()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "{\"a\":" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc2", Delta = "{\"b\":" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "1}" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc2", Delta = "2}" });

        Assert.Equal("{\"a\":1}", acc.Complete("tc1"));
        Assert.Equal("{\"b\":2}", acc.Complete("tc2"));
    }

    [Fact]
    public void Complete_MissingKey_ReturnsEmpty()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Empty(acc.Complete("nonexistent"));
    }

    [Fact]
    public void Complete_CalledTwice_ReturnsEmptyOnSecond()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "hello" });

        Assert.Equal("hello", acc.Complete("tc1"));
        Assert.Empty(acc.Complete("tc1"));
    }

    [Fact]
    public void HasPending_ExistingKey_ReturnsTrue()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "x" });

        Assert.True(acc.HasPending("tc1"));
        Assert.False(acc.HasPending("tc2"));
    }

    [Fact]
    public void Clear_RemovesAllPending()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "a" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc2", Delta = "b" });

        acc.Clear();

        Assert.False(acc.HasPending("tc1"));
        Assert.False(acc.HasPending("tc2"));
    }

    [Fact]
    public void OnArgs_EmptyDelta_StillAccumulates()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "start" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "end" });

        Assert.Equal("startend", acc.Complete("tc1"));
    }

    [Fact]
    public void MaxBufferBytes_DefaultIsOneMiB()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Equal(1_048_576, acc.MaxBufferBytes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void MaxBufferBytes_ZeroOrNegative_ThrowsArgumentOutOfRangeException(int invalidLimit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            "value",
            () => new ToolCallArgsAccumulator { MaxBufferBytes = invalidLimit }
        );
    }

    [Fact]
    public void OnArgs_NullArgsEvent_ThrowsArgumentNullException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentNullException>("args", () => acc.OnArgs(null!));
    }

    [Fact]
    public void OnArgs_NullToolCallId_ThrowsArgumentNullException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentNullException>(
            "toolCallId",
            () => acc.OnArgs(new ToolCallArgsEvent { ToolCallId = null!, Delta = "x" })
        );
    }

    [Fact]
    public void OnArgs_EmptyToolCallId_ThrowsArgumentException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentException>(
            "toolCallId",
            () => acc.OnArgs(new ToolCallArgsEvent { ToolCallId = string.Empty, Delta = "x" })
        );
    }

    [Fact]
    public void TryComplete_NullToolCallId_ThrowsArgumentNullException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentNullException>("toolCallId", () => acc.TryComplete(null!, out _));
    }

    [Fact]
    public void TryComplete_EmptyToolCallId_ThrowsArgumentException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentException>("toolCallId", () => acc.TryComplete(string.Empty, out _));
    }

    [Fact]
    public void Complete_NullToolCallId_ThrowsArgumentNullException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentNullException>("toolCallId", () => acc.Complete(null!));
    }

    [Fact]
    public void Complete_EmptyToolCallId_ThrowsArgumentException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentException>("toolCallId", () => acc.Complete(string.Empty));
    }

    [Fact]
    public void HasPending_NullToolCallId_ThrowsArgumentNullException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentNullException>("toolCallId", () => acc.HasPending(null!));
    }

    [Fact]
    public void HasPending_EmptyToolCallId_ThrowsArgumentException()
    {
        var acc = new ToolCallArgsAccumulator();

        Assert.Throws<ArgumentException>("toolCallId", () => acc.HasPending(string.Empty));
    }

    [Fact]
    public void TryComplete_ExistingKey_ReturnsTrueWithArgsAndRemovesBuffer()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "hello" });

        bool completed = acc.TryComplete("tc1", out string args);

        Assert.True(completed);
        Assert.Equal("hello", args);
        Assert.False(acc.HasPending("tc1"));
    }

    [Fact]
    public void TryComplete_MissingKey_ReturnsFalseWithEmptyArgs()
    {
        var acc = new ToolCallArgsAccumulator();

        bool completed = acc.TryComplete("missing", out string args);

        Assert.False(completed);
        Assert.Empty(args);
    }

    [Fact]
    public void TryComplete_CalledTwice_ReturnsFalseOnSecond()
    {
        var acc = new ToolCallArgsAccumulator();
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "hello" });

        Assert.True(acc.TryComplete("tc1", out string first));
        Assert.Equal("hello", first);
        Assert.False(acc.TryComplete("tc1", out string second));
        Assert.Empty(second);
    }

    [Fact]
    public void OnArgs_ExactMaxBufferBytes_Succeeds()
    {
        var acc = new ToolCallArgsAccumulator { MaxBufferBytes = 5 };
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "12" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "345" });

        Assert.Equal("12345", acc.Complete("tc1"));
    }

    [Fact]
    public void OnArgs_ExceedingMaxBufferBytesOnFirstDelta_ThrowsAndDoesNotRegisterPending()
    {
        var acc = new ToolCallArgsAccumulator { MaxBufferBytes = 4 };

        Assert.Throws<InvalidOperationException>(
            () => acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "12345" })
        );
        Assert.False(acc.HasPending("tc1"));
    }

    [Fact]
    public void OnArgs_ExceedingMaxBufferBytesAcrossDeltas_ThrowsAndPreservesExistingBuffer()
    {
        var acc = new ToolCallArgsAccumulator { MaxBufferBytes = 5 };
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "abc" });

        Assert.Throws<InvalidOperationException>(
            () => acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "def" })
        );
        Assert.True(acc.TryComplete("tc1", out string args));
        Assert.Equal("abc", args);
    }

    [Fact]
    public void OnArgs_MultiByteUtf8ExceedingMaxBufferBytes_ThrowsInvalidOperationException()
    {
        var acc = new ToolCallArgsAccumulator { MaxBufferBytes = 5 };

        // Each 'é' encodes to 2 UTF-8 bytes (3 chars = 6 bytes > 5).
        Assert.Throws<InvalidOperationException>(
            () => acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "ééé" })
        );
        Assert.False(acc.HasPending("tc1"));
    }

    [Fact]
    public void OnArgs_SeparateToolCallIds_EnforcesLimitIndependently()
    {
        var acc = new ToolCallArgsAccumulator { MaxBufferBytes = 4 };
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc1", Delta = "abcd" });
        acc.OnArgs(new ToolCallArgsEvent { ToolCallId = "tc2", Delta = "efgh" });

        Assert.Equal("abcd", acc.Complete("tc1"));
        Assert.Equal("efgh", acc.Complete("tc2"));
    }
}
