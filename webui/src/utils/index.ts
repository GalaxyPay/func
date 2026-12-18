import { couldBeCurvePoint } from "./ed25519-check";
import { networks } from "@/data";
import algosdk, { Address, modelsv2 } from "algosdk";

export async function delay(ms: number) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

// Whether version `latest` is newer than `current`, comparing numbers part by part
// ("5.10.0" > "5.9.1"). A leading "v" and any "-beta"/"+build" suffix are ignored.
// Unparseable versions are never newer, so a bad value can't prompt a downgrade.
export function isNewer(
  latest: string | null | undefined,
  current: string | null | undefined
): boolean {
  const parse = (v: string | null | undefined) => {
    const m = v?.trim().match(/^v?(\d+(?:\.\d+)*)(?:[-+].*)?$/);
    return m ? m[1].split(".").map(Number) : undefined;
  };
  const l = parse(latest);
  const c = parse(current);
  if (!l || !c) return false;
  for (let i = 0; i < Math.max(l.length, c.length); i++) {
    const diff = (l[i] ?? 0) - (c[i] ?? 0);
    if (diff !== 0) return diff > 0;
  }
  return false;
}

export function formatAddr(addr: string | undefined, length: number = 5) {
  if (!addr) return "";
  return `${addr?.substring(0, length)}...${addr?.substring(58 - length)}`;
}

export function b64(val: Buffer | Uint8Array | undefined) {
  return val ? Buffer.from(val).toString("base64") : undefined;
}

// Resolve a reset entry to its effective start date. Relative modes
// (year/month/today) are recomputed from the current date so the filter
// stays live and refreshes with each block, rather than being frozen at
// the moment the filter was selected. Custom mode keeps its stored date.
export function effectiveResetDate(entry?: {
  date: string;
  mode?: "year" | "month" | "today" | "custom";
}): string | undefined {
  if (!entry?.date) return undefined;
  const now = new Date();
  switch (entry.mode) {
    case "year":
      return new Date(now.getFullYear(), 0, 1).toLocaleDateString();
    case "month":
      return new Date(
        now.getFullYear(),
        now.getMonth(),
        1
      ).toLocaleDateString();
    case "today":
      return new Date(
        now.getFullYear(),
        now.getMonth(),
        now.getDate()
      ).toLocaleDateString();
    default:
      return entry.date;
  }
}

// Requests that never reached their target: the process isn't listening, the
// connection was refused, or the browser blocked or timed out the call. The
// browser reports these as a bare "Failed to fetch" (fetch/algosdk) or
// "Network Error" (axios), which says nothing about which process failed.
const networkCodes = [
  "ERR_NETWORK",
  "ERR_CONNECTION_REFUSED",
  "ECONNREFUSED",
  "ECONNRESET",
  "ECONNABORTED",
  "ETIMEDOUT",
  "EAI_AGAIN",
];

const networkMessages =
  /failed to fetch|network\s?error|load failed|fetch failed|connection refused|connection was reset|err_connection|err_network/i;

export function isNetworkError(err: any): boolean {
  if (!err) return false;
  // Anything carrying a response or status was reached and answered.
  if (err.response || err.status) return false;
  if (networkCodes.includes(err.code)) return true;
  if (["TimeoutError", "AbortError", "NetworkError"].includes(err.name))
    return true;
  return networkMessages.test(String(err.message ?? ""));
}

// Mobile browsers (notably Chrome-based ones on Android) freeze a background
// tab and drop its open requests, and on waking the network can take a few
// seconds to come back. A failure then says nothing about FUNC, so the status
// loop retries quietly instead of showing an error.
const wakeGraceMs = 15000;
let wokeAt = 0;
if (typeof document !== "undefined") {
  document.addEventListener("visibilitychange", () => {
    if (!document.hidden) wokeAt = Date.now();
  });
}

export function isWakeupError(err: any): boolean {
  if (!isNetworkError(err)) return false;
  return (
    document.hidden ||
    navigator.onLine === false ||
    Date.now() - wokeAt < wakeGraceMs
  );
}

// The FUNC service also serves this page, so with no explicit origin
// configured its API lives at the page's own origin.
const funcOrigin = (() => {
  try {
    return new URL(import.meta.env.VITE_ORIGIN || location.origin).origin;
  } catch {
    return location.origin;
  }
})();

// algod is reached through FUNC's own proxy, at the same origin as the API, so
// the page works on any port, scheme or reverse proxy and needs no node ports
// open. FUNC maps /algod/<network>/v2/... to that node's /v2/... on localhost.
export function algodBaseUrl(name: string): string {
  return `${funcOrigin}/algod/${name.toLowerCase()}`;
}

// A process reached through FUNC's own proxy, such as algod. FUNC answers on
// its behalf, so errorMessage() needs to know there are two processes that can
// fail: FUNC itself, or the one behind it.
export type ProxiedTarget = { proxied: string };

// Recover the origin an axios request was aimed at. Network failures from
// fetch/algosdk carry no request info, hence the optional caller-supplied
// target in errorMessage().
function requestOrigin(err: any): string | undefined {
  const config = err?.config;
  if (!config) return undefined;
  try {
    return new URL(config.url ?? "", config.baseURL || location.origin).origin;
  } catch {
    return undefined;
  }
}

function describeTarget(err: any, target?: string): string {
  if (target) return target;
  const origin = requestOrigin(err);
  if (!origin) return "the server";
  return origin === funcOrigin ? `the FUNC service (${origin})` : origin;
}

function errorDetail(err: any): string {
  const data = err?.response?.data;
  if (typeof data === "string" && data.trim()) return data.trim();
  if (data && typeof data === "object") {
    return data.message || data.error || JSON.stringify(data);
  }
  return err?.message || String(err);
}

// Build a message that names the process that failed. A network failure has no
// useful detail of its own, so name the service that couldn't be reached
// instead of passing the browser's opaque wording on to the user.
export function errorMessage(
  err: any,
  process: string,
  target?: string | ProxiedTarget
): string {
  const proxied = typeof target === "object" ? target.proxied : undefined;
  if (isNetworkError(err)) {
    // A proxied call that got no answer never reached FUNC, so name FUNC.
    const unreachable = proxied
      ? `the FUNC service (${funcOrigin})`
      : describeTarget(err, target as string | undefined);
    return `${process} failed: no response from ${unreachable} - check that it is running and not blocked by a firewall or network issue.`;
  }
  // FUNC answered, but the process behind its proxy didn't: 502 when FUNC
  // can't connect to it, 504 when it doesn't reply in time.
  if (proxied && [502, 504].includes(err?.response?.status ?? err?.status)) {
    return `${process} failed: no response from ${proxied} - check that the node is running.`;
  }
  if (err?.response?.status === 401) {
    return `${process} failed: sign in to FUNC first.`;
  }
  return `${process} failed: ${errorDetail(err)}`;
}

// Browsers only expose the Clipboard API and Web Crypto (which WalletConnect
// relies on) in a secure context: HTTPS or localhost. Opening the web UI from
// another machine over plain HTTP disables both, so point to the HTTPS port
// FUNC also serves the UI on (self-signed, so the browser asks to accept it).
export function insecureContextHint(): string {
  return `browsers only allow this over HTTPS. Open https://${location.hostname}:3537 instead and accept the self-signed certificate warning.`;
}

export async function copyToClipboard(text: string, success = "Copied") {
  const store = useAppStore();
  try {
    if (!window.isSecureContext || !navigator.clipboard)
      throw Error("Clipboard unavailable");
    await navigator.clipboard.writeText(text);
    store.setSnackbar(success, "info", 1000);
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(
      window.isSecureContext
        ? `Copy failed: ${errorDetail(err)}`
        : `Copy failed: ${insecureContextHint()}`,
      "error"
    );
  }
}

// Wallets that pair over WalletConnect, and so can't connect from an insecure
// context.
const walletConnectWallets = ["pera", "defly", "walletconnect", "biatec"];

export function walletNeedsSecureContext(walletId: string): boolean {
  return !window.isSecureContext && walletConnectWallets.includes(walletId);
}

export async function execAtc(
  atc: algosdk.AtomicTransactionComposer,
  algodClient: algosdk.Algodv2,
  success: string
) {
  const store = useAppStore();
  store.setSnackbar("Awaiting Signatures...", "info", -1);
  await atc.gatherSignatures();
  store.setSnackbar("Processing...", "info", -1);
  await atc.execute(algodClient, 10);
  store.setSnackbar(success, "success");
  store.refreshPart++;
}

async function getCatchpoint(name: string): Promise<string | undefined> {
  const resp = await axios({
    url: networks.find((n) => n.title === name)?.catchpointUrl,
  });
  return resp.data["last-catchpoint"];
}

export async function checkCatchup(
  algodStatus: modelsv2.NodeStatusResponse | undefined,
  name: string
) {
  // A node reporting catchup time is behind. One still at block 0 is new: it
  // needn't first find peers and start syncing block by block.
  if (algodStatus && (algodStatus.catchupTime || algodStatus.lastRound === 0n)) {
    const store = useAppStore();
    const catchpoint = await getCatchpoint(name);
    if (!catchpoint) throw Error("Invald Catchpoint");
    const [round, label] = catchpoint.split("#");
    const isCatchingUp = algodStatus?.catchpoint === catchpoint;
    const needsCatchUp = BigInt(round) - algodStatus?.lastRound > 20000n;
    if (!isCatchingUp && needsCatchUp) {
      await store.api.post(`${name}/catchup`, { round, label });
    }
  }
}

export async function getSuggestedParams(
  algodClient: algosdk.Algodv2
): Promise<algosdk.SuggestedParams> {
  const store = useAppStore();
  if (!store.account) throw Error("Invalid Account");
  const authAddrPk =
    store.account.authAddr?.publicKey ??
    Address.fromString(store.account.address).publicKey;
  const sp = await algodClient.getTransactionParams().do();
  if (!couldBeCurvePoint(authAddrPk)) sp.minFee = 3000n;
  return sp;
}
