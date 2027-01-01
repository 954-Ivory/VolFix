using VolFix.Core;
using Xunit;

namespace VolFix.Tests;

public sealed class RepairTests
{
    private readonly Guid Slider = Guid.NewGuid();
    private readonly Guid Echo = Guid.NewGuid();
    private readonly RepairPolicy policy = new();

    [Fact]
    public void RapidResumeNeverTakesTheMediaCard()
    {
        Assert.False(policy.UpdatePlayback(0, true, 500));
        Assert.False(policy.UpdatePlayback(100, false, 500));
        Assert.False(policy.UpdatePlayback(499, true, 500));
        Assert.False(policy.UpdatePlayback(520, false, 500));
        Assert.False(policy.UpdatePlayback(1019, false, 500));
        Assert.True(policy.UpdatePlayback(1020, false, 500));
        Assert.False(policy.UpdatePlayback(1050, true, 500));
    }

    [Fact]
    public void KeyboardRollbackCanReturnToTheStartOfSeveralSteps()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 26, 24, false, Guid.Empty);
        policy.VolumeChanged(22, 24, 22, false, Guid.Empty);
        policy.VolumeChanged(750, 22, 20, false, Guid.Empty);
        policy.VolumeChanged(1310, 20, 26, false, Echo);
        Assert.Null(policy.TakeWrite(1609, 26, false, true));
        Assert.Equal(new VolumeWrite(20, WriteReason.Correct), policy.TakeWrite(1610, 26, false, true));
        policy.VolumeChanged(1650, 20, 26, false, Echo);
        Assert.Null(policy.TakeWrite(2110, 26, false, true));
    }

    [Fact]
    public void AShortEchoCanRecoverAndPhysicalButtonsRemainIndependent()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(10, 44, 42, false, Guid.Empty);
        Assert.Equal(WriteReason.Resend, policy.TakeWrite(310, 42, false, true)?.Reason);
        policy.VolumeChanged(330, 42, 46, false, Echo);
        policy.VolumeChanged(422, 46, 42, false, Echo);
        Assert.Null(policy.TakeWrite(800, 42, false, true));
        policy.VolumeChanged(11000, 42, 36, false, Echo);
        policy.VolumeChanged(11650, 36, 31, false, Echo);
        Assert.Null(policy.TakeWrite(12200, 31, false, true));
    }

    [Fact]
    public void ManualAdjustmentReplacesStaleTargetAndMuteCancels()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 17, 50, false, Slider);
        policy.VolumeChanged(100, 50, 17, false, Echo);
        policy.VolumeChanged(150, 17, 12, false, Slider);
        Assert.Null(policy.TakeWrite(600, 12, false, false));
        Assert.Equal(new VolumeWrite(12, WriteReason.Resend), policy.TakeWrite(650, 12, false, true));
        policy.VolumeChanged(700, 12, 17, false, Echo);
        Assert.Null(policy.TakeWrite(1100, 17, true, true));
        Assert.Null(policy.TakeWrite(1200, 17, false, true));
    }

    [Fact]
    public void NewPlaybackCancelsAnUnconfirmedGesture()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(10, 8, 52, false, Slider);
        policy.UpdatePlayback(200, true, 500);
        policy.UpdatePlayback(400, false, 500);
        policy.UpdatePlayback(950, false, 500);
        Assert.Null(policy.TakeWrite(960, 52, false, true));
    }

    [Fact]
    public void NewCallerTagWorksAndAnIsolatedDeviceReportNeverBecomesATarget()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 10, 15, false, Guid.NewGuid());
        var newTag = Guid.NewGuid();
        policy.VolumeChanged(100, 15, 16, false, newTag);
        policy.VolumeChanged(200, 16, 6, false, newTag);
        Assert.Equal(new VolumeWrite(6, WriteReason.Resend), policy.TakeWrite(500, 6, false, true));
        policy.VolumeChanged(1200, 6, 16, false, Echo);
        Assert.Equal(new VolumeWrite(6, WriteReason.Correct), policy.TakeWrite(1500, 16, false, true));
        policy.VolumeChanged(5000, 6, 24, false, Echo);
        Assert.Null(policy.TakeWrite(5600, 24, false, true));
    }

    [Fact]
    public void SameCallerCanDeliberatelyReturnToAnEarlierLevel()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 40, 10, false, Slider);
        policy.VolumeChanged(100, 10, 40, false, Slider);
        Assert.Equal(new VolumeWrite(40, WriteReason.Resend), policy.TakeWrite(400, 40, false, true));
    }

    [Fact]
    public void ASecondControlLoweringVolumeNeverTriggersAnIncrease()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 5, 45, false, Slider);
        policy.VolumeChanged(100, 45, 5, false, Echo);
        Assert.Null(policy.TakeWrite(400, 5, false, true));
    }

    [Fact]
    public void NewLevelsAndExpiredRollbacksCannotTriggerCorrection()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 40, 10, false, Slider);
        policy.VolumeChanged(100, 10, 33, false, Echo);
        Assert.Equal(new VolumeWrite(33, WriteReason.Resend), policy.TakeWrite(400, 33, false, true));
        policy.VolumeChanged(500, 33, 10, false, Slider);
        policy.VolumeChanged(3001, 10, 33, false, Echo);
        Assert.Equal(new VolumeWrite(33, WriteReason.Resend), policy.TakeWrite(3301, 33, false, true));
    }

    [Fact]
    public void AnInferredFeedbackTagCanBecomeAnInputAgain()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 40, 10, false, Slider);
        policy.VolumeChanged(100, 10, 40, false, Echo);
        Assert.Equal(new VolumeWrite(10, WriteReason.Correct), policy.TakeWrite(400, 40, false, true));
        policy.VolumeChanged(500, 10, 40, false, Echo);
        Assert.Null(policy.TakeWrite(800, 40, false, true));
        policy.VolumeChanged(15100, 40, 22, false, Echo);
        Assert.Equal(new VolumeWrite(22, WriteReason.Resend), policy.TakeWrite(15400, 22, false, true));
    }

    [Fact]
    public void IdenticalEventsAreIndependentAcrossEndpoints()
    {
        policy.UpdatePlayback(0, false, 500);
        policy.VolumeChanged(0, 40, 10, false, Slider);
        policy.VolumeChanged(100, 10, 40, false, Echo);
        Assert.Equal(new VolumeWrite(10, WriteReason.Correct), policy.TakeWrite(400, 40, false, true));
        var other = new RepairPolicy();
        other.UpdatePlayback(0, false, 500);
        other.VolumeChanged(100, 10, 40, false, Echo);
        Assert.Equal(new VolumeWrite(40, WriteReason.Resend), other.TakeWrite(400, 40, false, true));
    }

    [Fact]
    public void PairingsDistinguishSameNameSpeakersAndIgnoreRemovedDevices()
    {
        const string controller = @"{1}.BTHENUM\{0000110B-0000-1000-8000-00805F9B34FB}\8&0&001122aabbcc_C00000000";
        var first = new PairedDevice("001122AABBCC", Guid.Empty, "Speaker");
        var second = new PairedDevice("001122AABBDD", Guid.Empty, "Speaker");
        Assert.Same(first, AudioDevice.FindPairing([second, first], controller, Guid.Empty));
        Assert.Null(AudioDevice.FindPairing([second], controller, Guid.Empty));
        Assert.Equal("bt:001122AABBCC", AudioDevice.Identify(controller, Guid.Empty, "old"));
        Assert.Null(AudioDevice.Identify(@"USB\VID_1234", Guid.NewGuid(), "usb"));
    }

    [Fact]
    public void LeAudioRetainsItsSelectionAcrossRenameAndEndpointReplacement()
    {
        const string controller = @"{1}.BTHLEAUDIO\Output";
        var container = Guid.NewGuid();
        var paired = new PairedDevice(null, container, "Headphones");
        var key = AudioDevice.Identify(controller, container, "old")!;
        var settings = new Preferences().WithDevice(key, true);
        var renamed = paired with { Name = "Travel" };
        var match = AudioDevice.FindPairing([renamed], controller, container);
        Assert.Equal("Travel", match?.Name);
        var newKey = AudioDevice.Identify(controller, container, "new")!;
        Assert.True(settings.Includes(newKey));
        Assert.Null(AudioDevice.FindPairing([renamed], controller, Guid.NewGuid()));
        Assert.Null(AudioDevice.FindPairing([], controller, container));
    }

    [Fact]
    public void DevicesAreOptInDeduplicatedAndBoundToTheDefaultEndpoint()
    {
        var id = Guid.NewGuid();
        const string a2dp = @"{1}.BTHENUM\{0000110B-0000-1000-8000-00805F9B34FB}_VID&01";
        Assert.Null(AudioDevice.Identify(@"{1}.BTHHFENUM\BTHHFPAUDIO", id, "mic"));
        var key = AudioDevice.Identify(a2dp, id, "a")!;
        Assert.Equal(key, AudioDevice.Identify(a2dp, id, "b"));
        var device = new AudioDevice(key, "a", "Speaker", true, true);
        var offline = device with { IsDefault = false, Connected = false, EndpointId = "b" };
        var different = offline with { Key = "other" };
        var merged = AudioDevice.Merge([different, offline, device]);
        Assert.Equal(2, merged.Length);
        Assert.Equal(device, merged[0]);
        var prefs = new Preferences();
        Assert.False(prefs.ShouldRepair(device));
        prefs = prefs.WithDevice(key, true);
        Assert.True(prefs.ShouldRepair(device));
        Assert.False(prefs.ShouldRepair(offline));
        Assert.False(prefs.ShouldRepair(different with { IsDefault=true, Connected=true }));
        Assert.False((prefs with { Enabled=false }).ShouldRepair(device));
    }
}
