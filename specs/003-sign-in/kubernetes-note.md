# Note for issue #86

Posted on 2026-12-26 as a
[comment on issue #86](https://github.com/sagar-pandit/methi-app/issues/86#issuecomment-8075648907).

---

Sign-in (`003-sign-in`, #89) was built for Docker Compose only. The files in `infra/k8s` now lack the
following. **As they are, the gateway does not start in Kubernetes**, because it has no session store.
The values Compose uses are in `infra/docker/docker-compose.yml`.

## New parts

- **Keycloak**: a deployment and service, its database and login (`methi_keycloak`), the realm import
  (`infra/docker/keycloak/methi-realm.json`) and one public HTTPS address that browsers use.
- **Session Redis**: a deployment and service with a password, reachable only by the gateway. It holds
  the sessions and the gateway's cookie encryption keys.

## Settings

| Service  | Setting                                | Notes                                             |
| -------- | -------------------------------------- | ------------------------------------------------- |
| Gateway  | `ConnectionStrings__Sessions`          | Secret. The gateway fails at start without it     |
| Gateway  | `SignIn__Authority`                    | Keycloak's public address                         |
| Gateway  | `SignIn__MetadataAddress`              | Keycloak's address inside the cluster             |
| Gateway  | `SignIn__ClientSecret`                 | Secret, shared with Keycloak                      |
| Gateway  | `ReverseProxy__Clusters__…__Address`   | For both `catalog` and `ordering`                 |
| Gateway  | `Https__RedirectPort`                  | The default, 5001, is only right for Compose      |
| Ordering | `Jwt__Issuer`, `Jwt__MetadataAddress`  | Without them no token is accepted                 |
| Keycloak | `GATEWAY_CLIENT_SECRET`, admin and database passwords, `KC_HOSTNAME` | Secrets except the host name |

`SAMPLE_USER_PASSWORD` is needed too if the cluster imports the sample accounts.

## HTTPS and the ingress

- The gateway redirects plain HTTP, except `/health` and `/metrics` on port 8080. If the ingress ends
  TLS and calls the gateway over HTTP, the gateway must trust the forwarded scheme and host from the
  ingress, or every request loops back as a redirect. This goes with reading the visitor's address, which
  is already listed above.
- The ingress needs a certificate. Cookies are `Secure` and do not work without HTTPS.
- The realm allows only `localhost` redirect addresses. The cluster's host name must be added for
  `/signin-oidc` and `/signout-callback-oidc`.
- `/auth/*`, `/signin-oidc` and `/signout-callback-oidc` must reach the gateway with their paths
  unchanged.
