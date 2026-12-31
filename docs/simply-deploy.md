# Deploy til Simply (bingo.kaspert.dk)

Push til `main` → CI → grøn → `deploy.yml` bygger og synkroniserer med Web Deploy. **Sync sletter alt på sitet, der ikke er i build'et**, undtagen `App_Data`, `logs` og `.well-known`. Sitet skal derfor være appens eget website med egen mappe.

## Secrets (environment `Production`)

| Secret | Bruges til |
|---|---|
| `SIMPLY_WEBDEPLOY_USERNAME`, `SIMPLY_WEBDEPLOY_PASSWORD` | Web Deploy-login |
| `ADMIN_CODE` | Admin i appen (kun tal er nemmest på telefonen) |
| `CLAUDE_API_KEY` | Valgfri. Lader admin bede Claude lede efter talen på nettet, hvis kongehuset.dk er længe om det |

## Røgtest

```bash
curl -A "Mozilla/5.0" https://bingo.kaspert.dk/api/health
```

Kør derefter en generalprøve under Admin: den viser også, om serveren må hente fra kongehuset.dk.
