using System.Runtime.CompilerServices;

// The add-ons route their callbacks through the trampolines and CallbackContext of the core assembly.
// Unity assembly definition names:
[assembly: InternalsVisibleTo("ManagedBass.BassAac")]
[assembly: InternalsVisibleTo("ManagedBass.BassMix")]
[assembly: InternalsVisibleTo("ManagedBass.BassOpus")]
// Assembly names of the NuGet packages:
[assembly: InternalsVisibleTo("ManagedBass.Aac")]
[assembly: InternalsVisibleTo("ManagedBass.Mix")]
[assembly: InternalsVisibleTo("ManagedBass.Opus")]
// MajdataPlay tests:
[assembly: InternalsVisibleTo("MajdataPlay.Tests.ThirdParty.ManagedBass")]
