using System.CommandLine;
using EmergencyKit.Cli;

var root = new RootCommand("EmergencyKit: measures the network, rates channels and sends over the most promising one.")
{
    CheckCommand.Create(),
    SendCommand.Create(),
    LabSetupCommand.Create(),
    LabTestCommand.Create(),
    LabSeriesCommand.Create(),
    SmokeTestCommand.Create(),
};

return await root.Parse(args).InvokeAsync().ConfigureAwait(false);
