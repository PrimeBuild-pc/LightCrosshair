using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class CommandPipeTests
{
    private static string Name() => "lc2-cmd-" + Guid.NewGuid().ToString("N");

    [Theory]
    [InlineData("toggle", "--toggle")]
    [InlineData("show", "--show")]
    [InlineData("hide", "--HIDE")]
    [InlineData("next", "--next")]
    [InlineData("previous", "--previous")]
    [InlineData("crosshair My sniper dot", "--crosshair", "My sniper dot")]
    public void CommandsAreRecognized(string line, params string[] args)
    {
        Assert.True(CommandPipe.TryParse(args, out string? parsed));
        Assert.Equal(line, parsed);
    }

    [Theory]
    [InlineData("--crosshair")]
    [InlineData("--crosshair", "")]
    [InlineData("--crosshair", "two\nlines")]
    [InlineData("--crosshair", "a", "b")]
    [InlineData("--toggle", "extra")]
    public void IncompleteCommandsAreCommandsThatDoNothing(params string[] args)
    {
        Assert.True(CommandPipe.TryParse(args, out string? parsed));
        Assert.Null(parsed);
    }

    [Theory]
    [InlineData]
    [InlineData("--cleanup")]
    [InlineData("--unknown")]
    public void OtherArgumentsKeepStartingTheApp(params string[] args) => Assert.False(CommandPipe.TryParse(args, out _));

    [Fact]
    public async Task OneCommandIsDeliveredAndItsAnswerBecomesTheExitCode()
    {
        string name = Name();
        var seen = new List<(string, string?)>();
        using var server = new CommandPipe(name, (verb, argument) =>
        {
            seen.Add((verb, argument));
            return Task.FromResult(argument == "Missing" ? CommandPipe.NotFound : CommandPipe.Ok);
        });
        // One after another: the server takes a single client at a time and comes back for the next.
        Assert.Equal(CommandPipe.ExitOk, await Task.Run(() => CommandPipe.Send(name, "toggle", 5000)));
        Assert.Equal(CommandPipe.ExitOk, await Task.Run(() => CommandPipe.Send(name, "crosshair Red  dot à", 5000)));
        Assert.Equal(CommandPipe.ExitFailed, await Task.Run(() => CommandPipe.Send(name, "crosshair Missing", 5000)));
        Assert.Equal([("toggle", null), ("crosshair", "Red  dot à"), ("crosshair", "Missing")], seen);
    }

    [Fact]
    public async Task ASilentOrOversizedClientDoesNotBlockTheNextOne()
    {
        string name = Name();
        int calls = 0;
        using var server = new CommandPipe(name, (_, _) => { calls++; return Task.FromResult(CommandPipe.Ok); });
        using (var silent = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            await silent.ConnectAsync(5000);
            Assert.Equal(CommandPipe.ExitOk, await Task.Run(() => CommandPipe.Send(name, "toggle", 8000)));
        }
        using (var flood = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            await flood.ConnectAsync(5000);
            try { await flood.WriteAsync(new byte[4096]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)); }
            catch (IOException) { } // The server may already have hung up.
        }
        Assert.Equal(CommandPipe.ExitOk, await Task.Run(() => CommandPipe.Send(name, "toggle", 8000)));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void NobodyListeningMeansNotRunning() => Assert.Equal(CommandPipe.ExitNotRunning, CommandPipe.Send(Name(), "toggle", 100));

    [Fact]
    public async Task DisposalEndsTheListener()
    {
        var server = new CommandPipe(Name(), (_, _) => Task.FromResult(CommandPipe.Ok));
        server.Dispose();
        await server.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        server.Dispose();
    }
}
