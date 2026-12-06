# ctb-prova-api

Piccola Web API .NET 10 per la prova end-to-end di claude-teams-bridge. Gestisce un elenco di cose da fare tenuto in memoria.

È il submodule `api/` del meta-repo [ctb-prova-meta](https://github.com/pietrocarpinacci-dufercodev/ctb-prova-meta).

## Endpoint

| Metodo | Percorso | Cosa fa |
| --- | --- | --- |
| GET | `/api/health` | stato del servizio |
| GET | `/api/todos` | elenco delle cose da fare, per id; `?priority=low\|medium\|high` filtra per priorità, 400 se il valore non è valido |
| GET | `/api/todos/{id}` | una cosa da fare, 404 se non esiste |
| POST | `/api/todos` | crea una cosa da fare (`{ "title": "...", "priority": "high" }`, `priority` facoltativo, default `medium`), 400 se il titolo è vuoto o la priorità non è valida |
| POST | `/api/todos/{id}/done` | segna una cosa come fatta |
| PUT | `/api/todos/{id}/priority` | cambia la priorità (`{ "priority": "low" }`) e restituisce la cosa aggiornata; 400 se la priorità manca o non è valida, 404 se non esiste |

Ogni cosa da fare ha la forma `{ "id": 1, "title": "...", "done": false, "priority": "medium" }`; `priority` vale `low`, `medium` o `high` (senza distinzione tra maiuscole e minuscole in ingresso).

## Comandi

```bash
dotnet build
dotnet test
dotnet run --project src/CtbProva.Api
```

I dati stanno in memoria e si perdono al riavvio: è un progetto di prova.
