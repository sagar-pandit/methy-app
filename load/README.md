# Load tests

[k6](https://grafana.com/docs/k6/) scripts that run against the local stack. CI does not run them: shared
runners are too slow and uneven for reliable numbers.

Start the stack (see the main [README](../README.md)), then run from the repository root, in PowerShell.
The script reads public pages only, so it needs no sign-in. It calls the gateway over HTTPS and accepts
the development certificate.

The gateway allows each network address only 120 requests a minute, and k6 sends everything from one
address. Raise the limit first, or most requests fail with 429:

```powershell
$env:RateLimit__PermitLimit = 1000000
docker compose --project-directory infra/docker up -d methi-gateway
docker compose --project-directory infra/docker --profile load run --rm k6
```

Afterwards, put the normal limit back:

```powershell
Remove-Item Env:RateLimit__PermitLimit
docker compose --project-directory infra/docker up -d methi-gateway
```

| Variable   | Default | Meaning                                         |
| ---------- | ------- | ----------------------------------------------- |
| `RATE`     | `100`   | Requests per second                             |
| `DURATION` | `30s`   | Time at the full rate, after a 15-second warmup |

To change one, add it before the service name: `run --rm -e RATE=500 k6`.

The run fails if 95% of responses are not under 1 second, if 1% or more requests fail, or if k6 cannot keep
up with the rate. The target is 5,800 requests per second, from the
[target design](../docs/architecture/target-architecture.md#load-target). Raise the rate in steps to find
the first bottleneck.

The script asks for the restaurant list and for one restaurant with its menu, in turn. On one computer the
numbers show how the parts compare and where they slow down, not that the design meets its target.
