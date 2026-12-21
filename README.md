# ![icon](assets/icon.png) Funk's Ultimate Node Controller (FUNC)

FUNC is a cross-platform service that makes it easy to spin up an Algorand node and start participating in consensus.

**📖 Documentation: [func.algo.xyz](https://func.algo.xyz)**

![screenshot](assets/screenshot.png)

## Install

### Windows

Open PowerShell and run:

```powershell
irm https://raw.githubusercontent.com/GalaxyPay/func/main/install.ps1 | iex
```

### Mac / Linux

```sh
curl -fsSL https://raw.githubusercontent.com/GalaxyPay/func/main/install.sh | sudo sh
```

Then open <http://localhost:3536> and follow [Getting Started](https://func.algo.xyz/getting-started).

Manual installs, uninstalling, remote access and everything else are covered in the [documentation](https://func.algo.xyz).

Need help? See [Getting Help](https://func.algo.xyz/support).

### Data folder

FUNC keeps its files (settings, `auth.json`, node data, logs, binaries) in:

| OS      | Location                 |
| ------- | ------------------------ |
| Windows | `C:\ProgramData\func`    |
| Mac     | `/usr/local/share/func`  |
| Linux   | `/usr/share/func`        |

## Build (for Developers)

You can fork the repo and let Github Actions do the build for you, or you can run:

- [package.ps1](package.ps1) (Windows): builds the setup into `Output\`
- [package.sh](package.sh) (Mac, Linux): builds the `.pkg` or `.deb` into `Output/`

With no arguments, each script builds for the OS and CPU architecture of the computer you run it on. To build for a different target, pass `-Arch amd64` or `-Arch arm64` to `package.ps1`, or pass `package.sh` an OS (`linux` or `darwin`), an architecture (`amd64` or `arm64`) and optionally a version (the default is the version in `webui/package.json`). `package.sh` can build macOS packages on Linux; that needs `mkbom` from [bomutils](https://github.com/hogliux/bomutils). For example:

```sh
./package.sh linux arm64
./package.sh darwin arm64 5.2.1
```

The files that go into the packages (service definitions, install scripts, the Inno Setup script) are in [packaging/](packaging).

To run the web UI from the Vite dev server against an installed FUNC service, point it at that service in `webui/.env.development.local`:

```sh
VITE_ORIGIN=http://localhost:3536
```

The UI reaches algod through the service's own `/algod/<network>/` proxy, so if the service runs on another machine just use its address (for example `http://192.168.1.100:3536`). The API sends no CORS headers by default, so you also need to allow the dev server's origin on the machine running the service: create a file named `func.json` in the [data folder](#data-folder), with the following contents, then restart the FUNC service:

```json
{ "Cors": { "Origins": ["http://localhost:3000"] } }
```

This file is only needed for development; a normal install never has one.

Dependencies include .NET Core 8, Node.js, pnpm, and Inno Setup.

### Documentation

The docs site lives in [docs/](docs) and is built with [VitePress](https://vitepress.dev). Pushing changes under `docs/` to `main` publishes it to [func.algo.xyz](https://func.algo.xyz). To preview it locally:

```sh
cd docs
pnpm install
pnpm dev
```
