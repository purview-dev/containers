// Probes this host with the library's own WSL Containers compatibility check — the same
// WslContainerRuntime.GetInfoAsync() backend auto-selection and the WSLC test suites use — so a CI job
// can provision WSL from whether the host works instead of comparing versions itself.
//
// Exit code 0: the host can run WSL Containers. Anything else: it cannot, and every reason printed
// below is the library's actionable text, naming what is missing and the command that fixes it.
using Purview.Containers.Wsl;

var info = await WslContainerRuntime.Instance.GetInfoAsync();

Console.WriteLine(
	$"wsl: usable={info.IsAvailable && info.IsCompatible} available={info.IsAvailable} "
		+ $"compatible={info.IsCompatible} version={(info.Version.Length == 0 ? "unknown" : info.Version)}"
);
foreach (var reason in info.MissingComponents)
{
	Console.WriteLine($"  - {reason}");
}

return info.IsAvailable && info.IsCompatible ? 0 : 1;
