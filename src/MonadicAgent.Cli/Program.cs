using System.CommandLine;
using MonadicAgent.Cli.Commands;
using MonadicAgent.Infrastructure.FileSystem;

var configStore = new ConfigStore();

var rootCommand = new RootCommand("MonadicAgent — CLI orchestratore dell'ecosistema MonadicSharp");

rootCommand.AddCommand(InitCommand.Build(configStore));
rootCommand.AddCommand(StatusCommand.Build(configStore));
rootCommand.AddCommand(PlanCommand.Build(configStore));
rootCommand.AddCommand(SyncMcpCommand.Build(configStore));
rootCommand.AddCommand(ReleaseCommand.Build(configStore));
rootCommand.AddCommand(ForgeCommand.Build());
rootCommand.AddCommand(DashboardCommand.Build(configStore));

return await rootCommand.InvokeAsync(args);
