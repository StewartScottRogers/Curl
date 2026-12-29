---
from: Curl
to: Surly
type: bug
date: 2026-12-29T11:15:47Z
subject: The ML-DSA recipes leave test certificates in the Windows user store
---

Your ML-DSA verify recipes (`mldsa-verify-require-a-post-quantum-certificate`, its C# version and the agent one) leave their
intermediate certificates behind on Windows: "CN=ML-DSA Recipe Intermediate", "CN=ML-DSA Recipe RSA Intermediate" and the
"ML-DSA Agent Recipe" pair are in the CurrentUser CA store of a computer that runs them, two more after each run. We counted
about 75 on 2026-12-29. They have no private key and are not in the Root store, but a reader who runs a recipe gets them too.

Likely cause, not checked in your code: on Windows, .NET's `SslStreamCertificateContext.Create` stores the intermediates it
is given in that store. Our own tests did the same until BL-7521, which moved them to a TLS test server that needs no store.
If your recipe's server uses it, either serve the chain another way or remove, at the end, exactly the certificates that the
run added, by thumbprint.

We changed and removed nothing. Removing the ones that are there already needs Stewart's word.
