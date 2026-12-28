namespace Curl.Original.Protocol.Http;

/// <summary>Pins how <see cref="HttpUploadTurns" /> lets the upload and the reading of the response alternate (BL-7363).</summary>
[TestClass]
public sealed class HttpUploadTurnsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AwaitOutOfTurnAsync_BeforeTurnsAreTaken_OnlyWaits()
    {
        HttpUploadTurns turns = new();
        TaskCompletionSource waitedFor = new();

        Task waiting = turns.AwaitOutOfTurnAsync(waitedFor.Task).AsTask();
        Assert.IsFalse(turns.TakeAsync().IsCompleted, "No turn is given up.");
        waitedFor.SetResult();

        await waiting.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsFalse(turns.AreTaken);
        Assert.IsFalse(turns.HandedOver.IsCompleted);
    }

    [TestMethod]
    public async Task AwaitOutOfTurnAsync_TaskHasCompleted_KeepsTheTurn()
    {
        HttpUploadTurns turns = new();
        turns.HandOver();

        await turns.AwaitOutOfTurnAsync(Task.CompletedTask);

        Assert.IsTrue(turns.AreTaken);
        Assert.IsTrue(turns.HandedOver.IsCompletedSuccessfully);
        Assert.IsFalse(turns.TakeAsync().IsCompleted, "The caller still has the turn.");
    }

    [TestMethod]
    public async Task AwaitResponseAsync_ReadHasCompletedAndTheUploadIsToLookAgain_LetsTheUploadHaveItsTurn()
    {
        HttpUploadTurns turns = new();
        turns.HandOver();
        Task upload = turns.TakeAsync();

        Task reading = turns.AwaitResponseAsync(Task.CompletedTask, isUploadToLookAgain: true).AsTask();
        Assert.IsTrue(upload.IsCompletedSuccessfully, "The turn was given up.");
        Assert.IsFalse(reading.IsCompleted, "The upload has the turn.");
        turns.GiveUp();

        await reading.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsFalse(turns.TakeAsync().IsCompleted, "The caller has the turn again.");
    }

    [TestMethod]
    public async Task AwaitResponseAsync_ReadHasCompletedAndTheUploadHasNothingToLookAt_KeepsTheTurn()
    {
        HttpUploadTurns turns = new();
        turns.HandOver();

        await turns.AwaitResponseAsync(Task.CompletedTask, isUploadToLookAgain: false);

        Assert.IsFalse(turns.TakeAsync().IsCompleted, "The caller still has the turn.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AwaitOutOfTurnAsync_TaskIsPending_GivesTheTurnUpAndHasItBackBeforeItGoesOn(bool taskFails)
    {
        HttpUploadTurns turns = new();
        turns.HandOver();
        TaskCompletionSource waitedFor = new();

        Task waiting = turns.AwaitOutOfTurnAsync(waitedFor.Task).AsTask();
        Task otherSide = turns.TakeAsync();
        Assert.IsTrue(otherSide.IsCompletedSuccessfully, "The turn was given up.");
        if (taskFails)
        {
            waitedFor.SetException(new IOException("reset"));
        }
        else
        {
            waitedFor.SetResult();
        }

        Assert.IsFalse(waiting.IsCompleted, "The other side has the turn.");
        turns.GiveUp();
        if (taskFails)
        {
            await Assert.ThrowsExactlyAsync<IOException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken));
        }
        else
        {
            await waiting.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        }

        Assert.IsFalse(turns.TakeAsync().IsCompleted, "The caller has the turn again.");
    }
}
