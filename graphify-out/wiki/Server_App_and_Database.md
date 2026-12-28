# Server App and Database

> 15 nodes · cohesion 0.21

## Key Concepts

- **app.js** (23 connections) — `Website/server/app.js`
- **createApp()** (16 connections) — `Website/server/app.js`
- **database.js** (8 connections) — `Website/server/database.js`
- **describeClient()** (8 connections) — `Website/server/http.js`
- **index.js** (8 connections) — `Website/server/index.js`
- **openDatabase()** (5 connections) — `Website/server/database.js`
- **handle()** (4 connections) — `Website/server/app.js`
- **backupDaily()** (4 connections) — `Website/server/database.js`
- **ref_node_http** (2 connections)
- **One Node 24 process with no npm packages** (2 connections) — `Website/CONTRACT.md`
- **setSecurityHeaders()** (2 connections) — `Website/server/app.js`
- **networkOf()** (2 connections) — `Website/server/http.js`
- **CONTENT_POLICY** (1 connections) — `Website/server/app.js`
- **config** (1 connections) — `Website/server/index.js`
- **stop()** (1 connections) — `Website/server/index.js`

## Relationships

- [Server Test Helpers](Server_Test_Helpers.md) (15 shared connections)
- [Server Accounts and API](Server_Accounts_and_API.md) (10 shared connections)
- [Co-op Server Relay](Co-op_Server_Relay.md) (5 shared connections)
- [Server Static Files](Server_Static_Files.md) (5 shared connections)
- [Server Save Slots](Server_Save_Slots.md) (4 shared connections)
- [Web Contracts and Pages](Web_Contracts_and_Pages.md) (2 shared connections)
- [Server Admin Commands](Server_Admin_Commands.md) (2 shared connections)

## Source Files

- `Website/CONTRACT.md`
- `Website/server/app.js`
- `Website/server/database.js`
- `Website/server/http.js`
- `Website/server/index.js`

## Audit Trail

- EXTRACTED: 64 (98%)
- INFERRED: 1 (2%)
- AMBIGUOUS: 0 (0%)

---

*Part of the graphify knowledge wiki. See [index](index.md) to navigate.*