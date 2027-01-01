if (!OperatingSystem.IsWindows()) return;
if (args.Contains("--falchion"))
{
    await FalchionChecks.Device();
    return;
}
await FalchionChecks.Run();
KeyMappingChecks.Run();
MidiPortChecks.Run();
RawKeySourceChecks.Run();
RegistrationChecks.Run();
GcPolicyChecks.Run();
Console.WriteLine("Windows input checks passed");
