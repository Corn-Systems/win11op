# Code signing

Unsigned downloads get the blue "Windows protected your PC" SmartScreen screen, and some
antivirus tools are harsher on unsigned tweak tools. Win11 Optimizer can be signed in two ways.
Both are optional: with nothing set up, everything still builds, just unsigned.

> A certificate proves who published the file. SmartScreen *reputation* still builds up over
> time as people download the signed releases, so the warning fades out rather than vanishing
> on day one.

---

## Option 1 — GitHub Actions + SignPath (free for open source)

The SignPath Foundation signs open-source projects at no cost. The certificate lives in their
HSM, so there's no key for you to lose or leak. Signing only happens on GitHub-hosted builds of
this repo, which is also what their open-source program requires.

1. **Apply** at <https://signpath.org> with the repo URL. They check that the project is open
   source (MIT ✔), has releases, and builds in CI (`.github/workflows/build.yml` ✔).
2. Once you're accepted, in the SignPath web app:
   - Create a **project** (for example `win11op`) linked to the GitHub repo.
   - Add an **artifact configuration** that signs any `.exe` in the uploaded artifact. The
     workflow uploads one exe at a time, zipped by GitHub, so this one config covers both the
     app and the installer:
     ```xml
     <artifact-configuration xmlns="http://signpath.io/artifact-configuration/v1">
       <zip-file>
         <pe-file path="*.exe">
           <authenticode-sign />
         </pe-file>
       </zip-file>
     </artifact-configuration>
     ```
   - Create a **signing policy** (for example `release-signing`) and add the GitHub
     trusted build system to it.
   - Create an **API token** for a CI user that can submit to that policy.
3. In the GitHub repo, **Settings → Secrets and variables → Actions**:
   - Secret `SIGNPATH_API_TOKEN` = the API token
   - Variable `SIGNPATH_ORGANIZATION_ID` = your SignPath organization ID
   - Variable `SIGNPATH_PROJECT_SLUG` = the project slug (`win11op`)
   - Variable `SIGNPATH_POLICY_SLUG` = the signing policy slug (`release-signing`)
4. Push a tag to release:
   ```
   git tag v1.6.0
   git push origin v1.6.0
   ```
   The workflow signs `Win11Optimizer.exe`, builds the installer around the signed exe, signs
   `Win11Optimizer-Setup.exe`, checks both signatures, writes `SHA256SUMS.txt`, and opens a
   **draft** release with all three files. Check it and press Publish.

Pull requests (and forks) never get the secret, so they always build unsigned.

---

## Option 2 — sign locally with your own certificate

`build-release.cmd` signs the portable exe, `Setup.exe` and the uninstaller when a certificate
is configured. Install the Windows SDK's **Signing Tools** (for `signtool.exe`), then set one of
these in the same command prompt before running it:

**A certificate in your certificate store** (also works for USB tokens and cloud HSMs that
expose the certificate to Windows):
```
set SIGN_CERT_SHA1=0123456789ABCDEF0123456789ABCDEF01234567
build-release.cmd
```

**A .pfx file:**
```
set SIGN_PFX=C:\certs\cornsystems.pfx
set SIGN_PFX_PASSWORD=your-password
build-release.cmd
```

Optional: `set SIGN_TIMESTAMP=<url>` to use another RFC 3161 timestamp server (the default is
`http://timestamp.digicert.com`). The timestamp keeps signatures valid after the certificate
expires.

Notes:
- Never commit a `.pfx` or its password. `.gitignore` doesn't know about them, so keep them
  outside the repo folder.
- A password with `%`, `"` or `^` in it confuses `cmd`. Use a token or the store thumbprint
  instead, or change the password.
- The script ends with `signtool verify /pa` on both release files, so a bad signature stops
  the build instead of shipping.
