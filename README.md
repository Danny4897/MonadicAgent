# MonadicAgent

**Tool 3 of 4 — MonadicWorkspace ecosystem**

CLI .NET 8 che orchestra l'intero ecosistema MonadicSharp da terminale.
Ogni pipeline interna usa MonadicSharp ROP — questo tool è sia strumento che demo vivente del paradigma Railway-Oriented Programming.

## Installazione

```bash
dotnet tool install -g --add-source ./nupkg MonadicAgent
```

Oppure da NuGet (quando pubblicato):

```bash
dotnet tool install -g MonadicAgent
```

## Comandi

| Comando | Descrizione |
|---|---|
| `monadic init` | Configurazione guidata interattiva |
| `monadic status [--json]` | Stato dell'ecosistema (GitHub + NuGet + Green Score) |
| `monadic plan [--context <path>]` | Piano d'azione suggerito |
| `monadic sync-mcp --mcp-path <path>` | Sincronizza MCP server con Claude Desktop |
| `monadic release <repo> [--dry-run] [--skip-tests]` | Pipeline di release completa |
| `monadic forge <analyze\|migrate\|report> [--path <path>]` | Wrapper avanzato su dotnet forge |
| `monadic dashboard [--port 3001]` | Avvia/apre MonadicDashboard |

## Configurazione

```bash
monadic init
```

Crea `~/.monadic/config.json`:

```json
{
  "github_token": "ghp_...",
  "nuget_api_key": "...",
  "repos": ["MonadicSharp", "MonadicLeaf", "monadic-sharp-mcp", "MonadicSharp-OpenCode"],
  "nuget_packages": ["MonadicSharp", "MonadicForge"],
  "mcp_path": "../monadic-sharp-mcp",
  "dashboard_port": 3001,
  "planner_port": 3002
}
```

Senza token, `monadic status` mostra dati mock con nota `[MOCK DATA]`.

## Architettura

```
MonadicAgent/
├── src/
│   ├── MonadicAgent.Cli/          # Comandi System.CommandLine + Spectre.Console
│   ├── MonadicAgent.Core/         # Pipelines ROP, Models, Config
│   └── MonadicAgent.Infrastructure/ # GitHub, NuGet, ProcessRunner, ConfigStore
└── tests/
    └── MonadicAgent.Core.Tests/   # 28 test xUnit
```

### Green Code Rules

Ogni file C# segue le regole MonadicWorkspace:
- Zero `try/catch` nudi — tutto via `Try.ExecuteAsync` / `Try.Execute`
- Pipeline `Result<T>` con short-circuit automatico
- `Map` solo per operazioni infallibili

## Sviluppo

```bash
dotnet build
dotnet test          # 28 test
dotnet pack src/MonadicAgent.Cli -c Release -o nupkg
dotnet tool install -g --add-source ./nupkg MonadicAgent
monadic --help
```
