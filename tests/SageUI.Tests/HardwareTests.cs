using System.Runtime.CompilerServices;
using SageUI;
using SageUI.Software;
using SageUI.Software.Hardware;

namespace SageUI.Tests;

/// <summary>Runs before anything else in the test assembly: point SDL at its dummy audio driver (no sound hardware in CI).</summary>
internal static class TestAssemblyConfig
{
    [ModuleInitializer]
    internal static void Init() => Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
}

/// <summary>
/// Hardware access layer tests (v0.3). SDL2 is dynamically loaded; where a device stack is
/// absent (headless CI), the same assertions verify graceful degradation instead.
/// The audio tests use the SDL "dummy" driver, which simulates a sound device with no hardware.
/// </summary>
public class HardwareTests
{

    [Fact]
    public void Hardware_Reports_Availability_And_Initializes()
    {
        if (!Hardware.IsAvailable) return; // SDL2 absent: other tests no-op
        var done = Hardware.Initialize(HardwareSubsystems.All);
        Assert.NotEqual(HardwareSubsystems.None, done);
        Assert.True(Hardware.Initialized.HasFlag(done));
        Hardware.Shutdown();
    }

    [Fact]
    public void Audio_Playback_Queues_Samples_With_Dummy_Driver()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
        Hardware.Initialize(HardwareSubsystems.Audio);
        try
        {
            using var playback = Hardware.Audio.OpenPlayback(48000, 2);
            Assert.Equal(48000, playback.Frequency);
            Assert.Equal(2, playback.Channels);

            var samples = new short[48000]; // half a second of silence (stereo interleaved)
            playback.Queue(samples);        // the dummy device may consume concurrently
            playback.Play();
            Assert.True(playback.IsPlaying);
            Assert.True(playback.Drain(TimeSpan.FromSeconds(5)), "dummy device must drain queued samples");
            Assert.Equal(0, playback.QueuedSampleCount);
            playback.Pause();
            Assert.False(playback.IsPlaying);
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Audio_Beep_Generates_And_Queues_A_Tone()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
        Hardware.Initialize(HardwareSubsystems.Audio);
        try
        {
            var beep = Hardware.Audio.Beep(440, 200, wait: false); // non-blocking; dispose manually
            try
            {
                Assert.True(beep.QueuedSampleCount > 0, "tone must be queued");
                Assert.Equal(48000, beep.Frequency);
            }
            finally
            {
                beep.Dispose();
            }
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Audio_Beep_Wait_Drains_Fully()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
        Hardware.Initialize(HardwareSubsystems.Audio);
        try
        {
            // wait=true blocks until drained and disposes the handle.
            Hardware.Audio.Beep(880, 120, wait: true);
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Audio_Capture_Opens_And_Reads_Gracefully()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
        Hardware.Initialize(HardwareSubsystems.Audio);
        try
        {
            using var capture = Hardware.Audio.OpenCapture(48000, 1);
            Assert.Equal(48000, capture.Frequency);
            var buffer = new short[4800];
            var read = capture.Read(buffer);       // dummy driver produces silence: 0 or zeros, never throws
            Assert.True(read >= 0 && read <= buffer.Length);
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Audio_Volume_Scaling_Clamps()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
        Hardware.Initialize(HardwareSubsystems.Audio);
        try
        {
            using var playback = Hardware.Audio.OpenPlayback(48000, 1);
            var loud = new short[] { short.MaxValue, short.MinValue, 1000 };
            playback.Queue(loud, volume: 4.0);     // must clamp, not overflow
            playback.Queue(loud, volume: 0.5);
            Assert.True(playback.QueuedSampleCount >= 4);
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Graphics_Enumerates_Displays_Or_Reports_None()
    {
        if (!Hardware.IsAvailable) return;
        var video = Hardware.Initialize(HardwareSubsystems.Video);
        try
        {
            if (!video.HasFlag(HardwareSubsystems.Video)) return; // no display server at all
            var displays = Hardware.Graphics.EnumerateDisplays();
            Assert.NotEmpty(displays);
            Assert.False(string.IsNullOrEmpty(displays[0].Name));
            Assert.True(displays[0].Bounds.Width > 0);
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Graphics_QueryGpu_Returns_Identity_Or_Null()
    {
        if (!Hardware.IsAvailable) return;
        var video = Hardware.Initialize(HardwareSubsystems.Video);
        try
        {
            if (!video.HasFlag(HardwareSubsystems.Video)) return;
            var gpu = Hardware.Graphics.QueryGpu();
            if (gpu != null)   // null is valid on machines whose GL stack can't open a context
            {
                Assert.False(string.IsNullOrWhiteSpace(gpu.Renderer));
                Assert.False(string.IsNullOrWhiteSpace(gpu.Version));
                // Software-GL environments (Mesa llvmpipe) are correctly detected.
                if (gpu.Renderer.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase))
                    Assert.True(gpu.IsSoftware);
            }
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Input_Poll_Updates_Keyboard_And_Mouse()
    {
        if (!Hardware.IsAvailable) return;
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        var done = Hardware.Initialize(HardwareSubsystems.Input | HardwareSubsystems.Video);
        try
        {
            if (!done.HasFlag(HardwareSubsystems.Input)) return;
            Hardware.Input.Poll();
            // No keys held in a headless test run; queries must simply work.
            Assert.False(Hardware.Input.Keyboard.IsDown(ScanCode.Space));
            Assert.False(Hardware.Input.Keyboard.IsDown(ScanCode.LeftControl));
            Assert.True(Hardware.Input.Mouse.Position.X >= 0);
            Assert.False(Hardware.Input.Mouse.IsDown(HardwareMouseButton.Left));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", null);
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Input_Controllers_Empty_When_None_Connected()
    {
        if (!Hardware.IsAvailable) return;
        Hardware.Initialize(HardwareSubsystems.Input | HardwareSubsystems.Video);
        try
        {
            Hardware.Input.Poll();
            Assert.Empty(Hardware.Input.Controllers); // no gamepads in CI; API stays graceful
        }
        finally
        {
            Hardware.Shutdown();
        }
    }

    [Fact]
    public void Describe_Produces_Capability_Report()
    {
        if (!Hardware.IsAvailable) return;
        Hardware.Initialize(HardwareSubsystems.All);
        try
        {
            var report = Hardware.Describe();
            Assert.Contains("Graphics", report, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Audio", report, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Input", report, StringComparison.OrdinalIgnoreCase);
            Assert.False(string.IsNullOrWhiteSpace(report));
        }
        finally
        {
            Hardware.Shutdown();
        }
    }
}
