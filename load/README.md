# Load tests

[k6](https://grafana.com/docs/k6/) scripts that run against the local stack. CI does not run them: shared
runners are too slow and uneven for reliable numbers.

Start the stack (see the main [README](../README.md)), then run from the repository root:

```sh
docker compose --project-directory infra/docker --profile load run --rm k6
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

The script calls only `/health` for now, because the services have no business endpoints yet. Its numbers
show that the test works, not that the design meets its target.
