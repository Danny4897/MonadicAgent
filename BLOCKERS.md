# BLOCKERS

## Risolti

### B-001 — MonadicSharp TaskResultExtensions type inference
**Problema:** `TaskResultExtensions.Bind<T,TResult>` non inferisce correttamente il tipo quando il binder è sync (`Result<T>` invece di `Task<Result<T>>`).
**Soluzione:** Pipeline riscritta in stile imperativo esplicito (if/return per ogni step) invece di catene fluent `.BindAsync(...)`. Mantiene full ROP: ogni step restituisce `Result<T>` con short-circuit.

### B-002 — MonadicSharp.Http non disponibile separatamente
**Problema:** `MonadicSharp.Http` non è un package NuGet separato nella versione 1.4.0.
**Soluzione:** Usato `System.Net.Http.HttpClient` con `Try.ExecuteAsync` wrapping, che è il pattern corretto per I/O HTTP senza `try/catch` nudi.

### B-003 — PromptStatus API non presente in Spectre.Console 0.49.1
**Problema:** `PromptStatus.Ok` / `PromptStatus.ValidationError` rinominati in `ValidationResult` nella versione usata.
**Soluzione:** Sostituito con `ValidationResult.Success()` / `ValidationResult.Error(...)`.

## Aperti

### B-004 — monadic status senza --json non stampa output in non-TTY
**Problema:** Spectre.Console rileva non-TTY (pipe/redirect) e sopprime output ANSI. In TTY interattivo funziona correttamente.
**Impatto:** Basso — comportamento previsto di Spectre.Console.
**Workaround:** Usare `monadic status --json` per output machine-readable.
