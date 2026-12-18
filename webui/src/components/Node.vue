<template>
  <div v-if="nodeStatus" class="node">
    <v-progress-linear
      indeterminate
      v-show="loading"
      class="node-progress"
      height="2"
    />
    <div class="node-overview">
      <section>
        <div class="section-label">Status</div>
        <div class="group">
          <div class="status-row">
            <span
              class="status-dot"
              :class="[
                `bg-${nodeLightState.color}`,
                { pulsate: nodeLightState.busy },
              ]"
            />
            Node
            <span class="status-text ellipsis">{{ nodeLightState.text }}</span>
          </div>
          <div class="status-row status-hint" v-if="nodeLightState.hint">
            {{ nodeLightState.hint }}
          </div>
          <div class="status-row status-hint" v-if="running && errorCount">
            {{ errorCount.toLocaleString() }}
            {{ errorCount === 1 ? "error" : "errors" }} in the node's log in the
            last day.
            <a href="#" class="status-link" @click.prevent="openLog('error')">
              View log
            </a>
          </div>
          <div class="status-row">
            <span
              class="status-dot"
              :class="[`bg-${consensus.color}`, { pulsate: consensus.busy }]"
            />
            Consensus
            <span class="status-text ellipsis">{{ consensus.text }}</span>
          </div>
          <div class="status-row status-hint" v-if="consensus.hint">
            {{ consensus.hint }}
          </div>
          <template v-if="running">
            <div
              class="status-row"
              :class="{ 'status-toggle': canExpandPeers }"
              :role="canExpandPeers ? 'button' : undefined"
              :tabindex="canExpandPeers ? 0 : undefined"
              :aria-expanded="canExpandPeers ? peersOpen : undefined"
              @click="togglePeers()"
              @keydown.enter="togglePeers()"
            >
              <span
                class="status-dot"
                :class="[`bg-${network.color}`, { pulsate: network.busy }]"
              />
              Network
              <span class="status-text ellipsis">{{ network.text }}</span>
              <v-icon
                v-if="canExpandPeers"
                :icon="peersOpen ? mdiChevronUp : mdiChevronDown"
                size="18"
                class="status-chevron"
              />
            </div>
            <div class="status-row status-hint" v-if="network.hint">
              {{ network.hint }}
            </div>
            <HealthDetails
              v-if="canExpandPeers && peersOpen"
              :health="health!"
              :now="healthNow"
            />
          </template>
          <div
            class="status-row"
            v-show="
              nodeStatus.retiStatus &&
              nodeStatus.retiStatus.serviceStatus !== 'Not Found'
            "
          >
            <span class="status-dot" :class="`bg-${retiColor}`" />
            Reti Running
            <v-chip
              v-show="retiUpdate"
              color="warning"
              class="ml-auto"
              @click="updateReti()"
            >
              Update
              <v-tooltip
                activator="parent"
                location="top"
                :text="`Update to ${retiLatest}`"
              />
            </v-chip>
          </div>
          <div
            class="status-row"
            v-show="
              nodeStatus.valarStatus &&
              nodeStatus.valarStatus.serviceStatus !== 'Not Found'
            "
          >
            <span class="status-dot" :class="`bg-${valarColor}`" />
            Valar Running
            <v-chip
              v-show="valarUpdate"
              color="warning"
              class="ml-auto"
              @click="updateValar()"
            >
              Update
              <v-tooltip
                activator="parent"
                location="top"
                :text="`Update to ${valarLatest}`"
              />
            </v-chip>
          </div>
          <div class="status-row text-dim" v-if="externalNote">
            <span class="ellipsis" :title="externalNote">{{
              externalNote
            }}</span>
          </div>
        </div>
        <Manage
          ref="manageRef"
          class="mt-3"
          :name="name"
          :node-status="nodeStatus"
          :status="status"
          @await-running="waitForRunning"
          @cancel-await="cancelWait"
          @show-log="openLog('warning')"
        />
      </section>
      <GettingStarted
        v-if="showGettingStarted"
        :node-status="nodeStatus"
        :synced="synced"
        :catching-up="!!algodStatus?.catchpoint"
        :last-round="algodStatus?.lastRound"
        :part-details="partDetails"
        :generating-key="generatingKey"
        :starting="!!manageRef?.loading"
        @create="manageRef?.createNode()"
        @start="manageRef?.startNode()"
        @generate="partRef?.showGenerateDialog()"
        @hide="finishGettingStarted()"
      />
      <section
        v-else-if="nodeStatus.serviceStatus === 'Running' && store.showAdvanced"
      >
        <div class="section-label d-flex">
          Overview
          <span class="ml-auto overview-info">{{ algodInfo }}</span>
        </div>
        <div class="group">
          <div class="overview-row">
            <span class="text-muted">Current Block</span>
            <span class="overview-value">{{ currentBlock }}</span>
          </div>
          <div class="overview-row">
            <span class="text-muted">Blocks Created</span>
            <v-btn
              size="x-small"
              :text="resetLabel"
              variant="outlined"
              class="reset-btn"
              :disabled="!algodStatus"
              @click="showResetDialog()"
            />
            <span class="overview-value">{{ blocksCreated }}</span>
          </div>
          <div class="overview-row">
            <span class="text-muted">Online Stake</span>
            <span class="overview-value">{{ onlineStakeText }}</span>
          </div>
        </div>
        <Health v-if="health" :health="health" v-model:range="healthRange" />
      </section>
      <section v-else-if="nodeStatus.serviceStatus === 'Running'">
        <div class="section-label">Overview</div>
        <div class="stats-grid">
          <v-card class="stat-card">
            <div class="stat-label">Current Block</div>
            <div class="stat-value">{{ currentBlock }}</div>
          </v-card>
          <v-card class="stat-card">
            <div class="stat-label">
              Blocks Created
              <v-btn
                size="x-small"
                :text="resetLabel"
                variant="outlined"
                class="ml-auto reset-btn"
                :disabled="!algodStatus"
                @click="showResetDialog()"
              />
            </div>
            <div class="stat-value">{{ blocksCreated }}</div>
          </v-card>
          <v-card v-if="!xs" class="stat-card">
            <div class="stat-label">Online Accounts</div>
            <div class="stat-value">
              {{ partDetails ? partDetails.activeKeys : "-" }}
            </div>
          </v-card>
          <v-card class="stat-card">
            <div class="stat-label">Online Stake</div>
            <div class="stat-value">{{ onlineStakeText }}</div>
          </v-card>
        </div>
      </section>
    </div>
    <section v-if="algodStatus?.catchpoint" class="node-section">
      <div class="section-head">
        <span class="section-label">Fast Catchup</span>
        <span class="ml-auto text-dim font-mono text-caption">
          Block:
          {{
            algodStatus.catchpoint.substring(
              0,
              algodStatus.catchpoint.indexOf("#")
            )
          }}
        </span>
      </div>
      <div class="group">
        <div class="catchup-row" v-for="prog in catchupProgress">
          <div class="d-flex">
            {{ prog.name }}
            <span class="ml-auto text-muted">
              {{
                prog.verified > 0
                  ? "(Verifying)"
                  : prog.processed > 0 && prog.processed < 100
                    ? "(Processing)"
                    : ""
              }}
            </span>
          </div>
          <v-progress-linear
            v-show="prog.processed != 100"
            :model-value="prog.processed"
            color="warning"
            rounded
            height="4"
          />
          <v-progress-linear
            v-show="prog.processed == 100"
            :model-value="prog.verified"
            rounded
            height="4"
          />
        </div>
      </div>
    </section>
    <Participation
      ref="partRef"
      v-if="algodClient && (algodStatus?.lastRound || 0) > 100"
      :name="name"
      :token="nodeStatus.token"
      :algod-client="algodClient"
      :status="status"
      :current-round="algodStatus?.lastRound"
      @part-details="(val) => (partDetails = val)"
      @generating-key="(val) => (generatingKey = val)"
      @block-timestamps="(val) => (blockTimestamps = val)"
    />
    <BlocksCalendar
      v-if="name === 'Algorand' && nodeStatus.serviceStatus === 'Running'"
      :name="name"
      :timestamps="blockTimestamps"
    />
    <p
      class="footnote text-center mt-8"
      v-show="nodeStatus?.serviceStatus === 'Running'"
    >
      This dashboard does NOT need to be open for the node to run. In fact, it
      is more efficient to close it when you are not using it.
    </p>
    <Log
      :visible="showLog"
      :name="name"
      :start-level="logLevel"
      @close="showLog = false"
    />
    <v-dialog v-model="showReset" max-width="380" persistent>
      <v-card>
        <v-card-title class="d-flex">
          Count Blocks
          <v-spacer />
          <v-icon :icon="mdiClose" @click="showReset = false" />
        </v-card-title>
        <v-card-text>
          <v-radio-group v-model="mode" density="compact" hide-details>
            <v-radio value="all" label="All-Time" />
            <v-radio value="year" label="This Year" />
            <v-radio value="month" label="This Month" />
            <v-radio value="today" label="Today" />
            <v-radio value="custom" label="Since..." />
          </v-radio-group>
          <v-text-field
            :disabled="mode !== 'custom'"
            v-model="date"
            label="Date"
            hide-details
            class="font-mono"
            clearable
            persistent-clear
            hint="YYYY-MM-DD"
          />
        </v-card-text>
        <v-card-actions>
          <v-btn
            text="Save"
            color="primary"
            variant="flat"
            @click="setResetDate()"
          />
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>

<script setup lang="ts">
import { AlgodFunc, algodTarget } from "@/clients";
import { NodeHealth, NodeStatus, PartDetails } from "@/types";
import {
  checkCatchup,
  delay,
  effectiveResetDate,
  errorMessage,
  isWakeupError,
} from "@/utils";
import {
  consensusLight,
  formatDuration,
  networkLight,
  nodeLight,
  recentErrors,
} from "@/utils/health";
import { mdiChevronDown, mdiChevronUp, mdiClose } from "@mdi/js";
import { modelsv2 } from "algosdk";
import { useDisplay } from "vuetify";

const store = useAppStore();
const { xs } = useDisplay();
const props = defineProps({ name: { type: String, required: true } });
const nodeStatus = ref<NodeStatus>();
const loading = ref(false);
const algodStatus = ref<modelsv2.NodeStatusResponse>();
const showLog = ref(false);
const logLevel = ref("warning");

function openLog(level: string) {
  logLevel.value = level;
  showLog.value = true;
}
const retiLatest = ref<string>();
const valarLatest = ref<string>();
const partDetails = ref<PartDetails>();
const generatingKey = ref(false);
const showReset = ref(false);
const blockTimestamps = ref<number[]>([]);

const retiRunning = computed(
  () => nodeStatus.value?.retiStatus?.exeStatus === "Running"
);

const retiUpdate = computed(() => {
  const current = nodeStatus.value?.retiStatus?.version;
  if (!current || !retiLatest.value) return false;
  const trimL = current.slice(current.indexOf("version") + 8);
  return trimL.slice(0, trimL.indexOf(" ")) !== retiLatest.value;
});

const valarUpdate = computed(() => {
  const current = nodeStatus.value?.valarStatus?.version;
  if (!current || !valarLatest.value) return false;
  return current !== valarLatest.value;
});

const isSyncing = computed(() => !!algodStatus.value?.catchupTime);
// When the node last finished catching up, as after an internet outage.
const syncedAt = ref<number>();
watch(isSyncing, (now, before) => {
  if (before && !now) syncedAt.value = Date.now();
});

// What FUNC gathers in the background from the node's log and metrics. Reading
// it is cheap, so the dashboard checks it every few seconds while the node runs.
const healthMs = 10000;
// All online stake changes slowly; it scales how often the node should vote.
const supplyMs = 10 * 60 * 1000;
const health = ref<NodeHealth>();
// The advanced section's charts: the last day unless the user picks otherwise.
const healthRange = ref("24h");
const healthNow = ref(new Date());
const onlineStake = ref<number>();
let supplyAt = 0;
let healthTimer: ReturnType<typeof setInterval> | undefined;

async function refreshHealth() {
  if (nodeStatus.value?.serviceStatus !== "Running") {
    health.value = undefined;
    return;
  }
  const name = props.name;
  const range = healthRange.value;
  try {
    const resp = await store.api.get<NodeHealth>(`${name}/health`, {
      params: { range },
    });
    // An answer for a node or range the user has since left is out of date.
    if (name !== props.name || range !== healthRange.value) return;
    health.value = resp.data;
    healthNow.value = new Date();
  } catch (err) {
    // The next refresh tries again; the row keeps what it last knew.
    console.error(err);
  }
  if (algodClient.value && Date.now() - supplyAt > supplyMs) {
    try {
      const supply = await algodClient.value.supply().do();
      onlineStake.value = Number(supply.onlineMoney);
      supplyAt = Date.now();
    } catch {
      // Without it the Health row just doesn't judge voting.
    }
  }
}

watch(healthRange, () => refreshHealth());

watch(
  () => props.name,
  () => {
    health.value = undefined;
    onlineStake.value = undefined;
    supplyAt = 0;
    refreshHealth();
  }
);

const running = computed(() => nodeStatus.value?.serviceStatus === "Running");

const manageRef = ref<{
  createNode: () => void;
  startNode: () => void;
  loading: boolean;
}>();
const partRef = ref<{ showGenerateDialog: () => void }>();

// Synced far enough that the Participation Keys section shows.
const synced = computed(
  () =>
    running.value &&
    !isSyncing.value &&
    !algodStatus.value?.catchpoint &&
    (algodStatus.value?.lastRound ?? 0n) > 100n
);

// Getting Started walks a new node through to its first key online, then is
// gone for good, as it is once the user hides it.
const gettingStartedKey = computed(() => `gettingStartedDone:${props.name}`);
const gettingStartedDone = ref(false);

function readGettingStartedDone() {
  try {
    gettingStartedDone.value = !!localStorage.getItem(gettingStartedKey.value);
  } catch {
    gettingStartedDone.value = false;
  }
}
readGettingStartedDone();
watch(gettingStartedKey, readGettingStartedDone);

function finishGettingStarted() {
  gettingStartedDone.value = true;
  try {
    localStorage.setItem(gettingStartedKey.value, "true");
  } catch {
    // Without storage it just shows again next visit.
  }
}

watch(
  () => partDetails.value?.activeKeys,
  (active) => {
    if (active) finishGettingStarted();
  }
);

const showGettingStarted = computed(() => {
  if (gettingStartedDone.value || !nodeStatus.value) return false;
  if (nodeStatus.value.serviceStatus === "Unknown") return false;
  // A synced node's keys are still loading: don't flash the steps at a node
  // that may already be online.
  if (synced.value && !partDetails.value) return false;
  return !partDetails.value?.activeKeys;
});

// In advanced mode the Network row opens to list the node's peers.
const peersOpen = ref(false);
const canExpandPeers = computed(() => !!store.showAdvanced && !!health.value);

function togglePeers() {
  if (canExpandPeers.value) peersOpen.value = !peersOpen.value;
}

const errorCount = computed(() =>
  health.value ? recentErrors(health.value, healthNow.value) : 0
);

// algod's version and how long it has been running, beside the Overview title.
const algodInfo = computed(() => {
  const h = health.value;
  if (!h) return "";
  const parts: string[] = [];
  if (h.version) parts.push(`algod ${h.version}`);
  if (h.startedAt) {
    const up = (healthNow.value.getTime() - Date.parse(h.startedAt)) / 1000;
    parts.push(`up ${formatDuration(up)}`);
  }
  return parts.join(" · ");
});

const currentBlock = computed(() =>
  algodStatus.value ? algodStatus.value.lastRound.toLocaleString() : "-"
);
const blocksCreated = computed(() =>
  partDetails.value?.proposals == null
    ? "-"
    : partDetails.value.proposals.toLocaleString()
);
const onlineStakeText = computed(() =>
  partDetails.value
    ? (partDetails.value.activeStake / 10 ** 6).toLocaleString()
    : "-"
);

const nodeLightState = computed(() =>
  nodeLight({
    serviceStatus: nodeStatus.value?.serviceStatus,
    startsAtBoot: nodeStatus.value?.startsAtBoot,
    lastRound: algodStatus.value?.lastRound,
    syncing: isSyncing.value,
    generatingKey: generatingKey.value,
  })
);

const consensus = computed(() => {
  const synced = !isSyncing.value;
  const part = partDetails.value;
  // Voting is only judged once the node is synced, as it can't vote before.
  const stake =
    synced &&
    (algodStatus.value?.lastRound ?? 0n) > 0n &&
    part &&
    onlineStake.value
      ? { stake: part.activeStake, online: onlineStake.value }
      : undefined;
  return consensusLight(
    {
      running: running.value,
      synced,
      generatingKey: generatingKey.value,
      onlineAccounts: part?.activeKeys,
      stake,
      health: health.value,
      lastRound: algodStatus.value ? Number(algodStatus.value.lastRound) : undefined,
      activeRound: part?.activeRound,
      syncedAt: syncedAt.value,
    },
    healthNow.value
  );
});

const network = computed(() => {
  const round = algodStatus.value?.lastRound;
  const settling = round == null || round === 0n || isSyncing.value;
  return networkLight(health.value, healthNow.value, settling);
});

const retiColor = computed(() => (retiRunning.value ? "success" : "error"));

// The Valar daemon has no health endpoint; the backend reports exeStatus from
// recent log activity (null = service up but nothing logged yet, Stopped =
// service up but the log has gone stale).
const valarColor = computed(() => {
  const vs = nodeStatus.value?.valarStatus;
  if (vs?.serviceStatus !== "Running") return "error";
  if (vs.exeStatus === "Running") return "success";
  return vs.exeStatus === "Stopped" ? "warning" : "icon";
});

// A node installed by apt, NodeKit or update.sh: managed in place, or found.
const externalNote = computed(() => {
  const ext = nodeStatus.value?.external;
  if (ext) return `Existing ${ext.manager} node: ${ext.dataDir}`;
  const found = nodeStatus.value?.detected;
  if (!found) return "";
  return found.network === "mainnet"
    ? `Existing node found: ${found.dataDir}`
    : `Existing ${found.network ?? "unknown"} node found: ${found.dataDir}`;
});

const status = computed(() =>
  isSyncing.value
    ? "Syncing"
    : nodeStatus.value
      ? nodeStatus.value.serviceStatus
      : "Unknown"
);

const algodClient = ref<AlgodFunc>();

// Names the endpoint algod calls are aimed at, so a connection failure says
// which process couldn't be reached.
const algodEndpoint = computed(() => algodTarget(algodClient.value?.baseUrl));

onBeforeMount(async () => {
  await getAllStatus();
  refreshHealth();
  healthTimer = setInterval(refreshHealth, healthMs);
});

let unmounted = false;

onBeforeUnmount(() => {
  unmounted = true;
  refreshing = false;
  awaitingStart = false;
  clearInterval(healthTimer);
});

let refreshing = false;
let awaitingStart = false;

function cancelWait() {
  awaitingStart = false;
}

// After a Create/Start the service may not bind immediately (notably while a
// previous instance releases the network port), and on macOS/Linux the service
// manager keeps retrying. Poll until algod actually answers, keeping the user
// informed and refreshing the dashboard once it's truly serving.
async function waitForRunning() {
  if (awaitingStart) return;
  awaitingStart = true;
  store.setSnackbar(
    "Node starting - please wait. This can take a minute, especially after an update. The dashboard will refresh automatically.",
    "info",
    -1
  );
  const startTime = Date.now();
  try {
    while (awaitingStart) {
      await getNodeStatus();
      if (nodeStatus.value?.serviceStatus === "Not Found") {
        store.setSnackbar("Node service not found.", "error");
        return;
      }
      try {
        await algodClient.value?.status().do();
        // algod is answering, so the node is genuinely up. Refresh service +
        // algod status together so the steady-state autoRefresh kicks in.
        await getAllStatus();
        store.setSnackbar("Node Running", "success");
        await startCatchup();
        return;
      } catch {
        // Not serving yet — keep waiting.
      }
      if (Date.now() - startTime > 300000) {
        store.setSnackbar(
          "Node did not start within 5 minutes. Check the service status and try again.",
          "error"
        );
        return;
      }
      await delay(3000);
    }
  } finally {
    awaitingStart = false;
  }
}
let pendingStatus: Promise<modelsv2.NodeStatusResponse> | null = null;
let pendingRound = -1n;

async function autoRefresh() {
  if (refreshing) return;
  refreshing = true;
  while (refreshing) {
    try {
      if (
        nodeStatus.value?.serviceStatus !== "Running" ||
        store.downloading ||
        !algodClient.value
      ) {
        algodStatus.value = undefined;
        await delay(500);
        continue;
      }
      // algod answers wait-for-block-after with 503 during fast catchup, so
      // poll status directly until the catchpoint is applied.
      if (algodStatus.value?.catchpoint) {
        pendingStatus = null;
        await delay(1000);
        algodStatus.value = await algodClient.value.status().do();
        retry = false;
        continue;
      }
      const round = algodStatus.value?.lastRound ?? 0n;
      // Reuse the in-flight statusAfterBlock for the same round so a stalled
      // wait doesn't pile up long-poll connections (browsers cap ~6 per host).
      if (!pendingStatus || pendingRound !== round) {
        pendingRound = round;
        pendingStatus = algodClient.value.statusAfterBlock(round).do();
      }
      // Blocks average ~2.8s. If statusAfterBlock waits noticeably longer the
      // node is likely catching up — where lastRound advances in bursts or
      // stays at 0 during fast catchup, and catchupTime is not always
      // reported — so poll directly to keep the counter and catchup progress
      // live without relying on catchupTime.
      const next = await Promise.race([
        pendingStatus,
        delay(4000).then(() => null),
      ]);
      if (next) {
        pendingStatus = null;
        algodStatus.value = next;
      } else {
        algodStatus.value = await algodClient.value.status().do();
      }
      retry = false;
      await checkReti();
      await checkValar();
    } catch (err: any) {
      // Drop the cached promise so a rejected statusAfterBlock isn't re-raced.
      pendingStatus = null;
      if (err.status === 503) {
        // Fast catchup began between polls; the next pass sees the catchpoint
        // in status and stops long-polling.
        try {
          algodStatus.value = await algodClient.value?.status().do();
        } catch {
          // Handled by the next pass.
        }
        await delay(1000);
      } else if (!retry) {
        retry = true;
        await getAllStatus();
      } else {
        console.error(err);
        if (err.status !== 502 && !store.downloading && !isWakeupError(err))
          store.setSnackbar(
            errorMessage(err, "Node status update", algodEndpoint.value),
            "error"
          );
        await delay(500);
      }
    }
  }
}

watch(
  () => store.refreshStatus,
  async () => await getAllStatus()
);

async function getAllStatus() {
  await getNodeStatus();
  await getAlgodStatus();
}

async function getNodeStatus() {
  try {
    const oldStatus: NodeStatus | undefined = nodeStatus.value
      ? JSON.parse(JSON.stringify(nodeStatus.value))
      : undefined;
    const resp = await store.api.get(props.name);
    nodeStatus.value = resp.data;
    if (nodeStatus.value?.updating && !store.downloading) watchUpdate();
    store.machineName = nodeStatus.value?.machineName;
    store.isWindows = nodeStatus.value?.isWindows;
    if (nodeStatus.value?.serviceStatus !== "Running") {
      refreshing = false;
    }
    if (
      nodeStatus.value &&
      (oldStatus?.port !== nodeStatus.value.port ||
        oldStatus?.token !== nodeStatus.value.token)
    ) {
      algodClient.value = new AlgodFunc(props.name, nodeStatus.value);
      await delay(500);
    }
  } catch (err: any) {
    console.error(err);
    if (!isWakeupError(err))
      store.setSnackbar(errorMessage(err, "Get service status"), "error");
  }
}

// An update this page didn't start (auto-update, another browser) stops the node for
// a while, and the status loop stops with it. Show the update screen until it's done.
async function watchUpdate() {
  store.downloading = true;
  try {
    while (!unmounted) {
      await delay(2000);
      try {
        const { data } = await store.api.get<NodeStatus>(props.name);
        if (!data.updating) break;
      } catch {
        // FUNC may be briefly unreachable; check again.
      }
    }
    await store.refreshGoalVersion();
  } catch (err: any) {
    console.error(err);
  } finally {
    store.downloading = false;
    store.refreshStatus++;
  }
}

let restartAttempted = false;
let retry = false;

async function getAlgodStatus() {
  try {
    if (nodeStatus.value?.serviceStatus === "Running" && !store.downloading) {
      algodStatus.value = await algodClient.value?.status().do();
    } else {
      algodStatus.value = undefined;
    }
    retry = false;
    await checkReti();
    await checkValar();
    if (nodeStatus.value?.serviceStatus === "Running" && !refreshing) {
      autoRefresh();
    }
  } catch (err: any) {
    if (!retry) {
      retry = true;
      await getAllStatus();
      return;
    }
    console.error(err);
    if (err.status !== 502 && !store.downloading && !isWakeupError(err))
      store.setSnackbar(
        errorMessage(err, "Get node status", algodEndpoint.value),
        "error"
      );
  }
}

async function checkReti() {
  if (nodeStatus.value?.retiStatus?.version && !retiLatest.value) {
    // Only used to flag an available update, so a GitHub outage shouldn't
    // surface as a node status failure or break the refresh loop.
    try {
      const releases = await axios({
        url: "https://api.github.com/repos/algorandfoundation/reti/releases/latest",
      });
      retiLatest.value = releases.data.name;
    } catch (err: any) {
      console.error(errorMessage(err, "Check for Reti updates"), err);
    }
  }
  if (
    nodeStatus.value?.retiStatus?.serviceStatus === "Running" &&
    nodeStatus.value.retiStatus.exeStatus === "Stopped" &&
    !store.stoppingReti &&
    !restartAttempted
  ) {
    restartAttempted = true;
    console.error("reti not running - attempting restart");
    await store.api.put("reti/stop");
    await store.api.put("reti/start");
  }
}

let lastValarPoll = 0;

async function checkValar() {
  if (nodeStatus.value?.valarStatus?.version && !valarLatest.value) {
    // Only used to flag an available update, so a PyPI outage shouldn't
    // surface as a node status failure or break the refresh loop.
    try {
      const resp = await axios({
        url: "https://pypi.org/pypi/valar_daemon/json",
      });
      valarLatest.value = resp.data.info.version;
    } catch (err: any) {
      console.error(errorMessage(err, "Check for Valar updates"), err);
    }
  }
  // Node status is only fetched on explicit triggers, so right after a start
  // the snapshot shows the service Running before the daemon has logged
  // anything (exeStatus null) and would stay grey until a manual refresh.
  // While the daemon isn't confirmed live, re-poll the service status on a
  // throttle so the badge settles on its own. Stops once it reports Running.
  // No auto-restart here: systemd/launchd/SCM recovery already restart a
  // crashed daemon.
  const vs = nodeStatus.value?.valarStatus;
  if (
    vs?.serviceStatus === "Running" &&
    vs.exeStatus !== "Running" &&
    Date.now() - lastValarPoll > 3000
  ) {
    lastValarPoll = Date.now();
    await getNodeStatus();
  }
}

const catchupProgress = computed(() => {
  if (!algodStatus.value?.catchpoint) return undefined;
  return [
    {
      name: "Accounts",
      processed:
        ((algodStatus.value.catchpointProcessedAccounts || 0) /
          (algodStatus.value.catchpointTotalAccounts || 0)) *
        100,
      verified:
        ((algodStatus.value.catchpointVerifiedAccounts || 0) /
          (algodStatus.value.catchpointTotalAccounts || 0)) *
        100,
    },
    {
      name: "KVs",
      processed:
        ((algodStatus.value.catchpointProcessedKvs || 0) /
          (algodStatus.value.catchpointTotalKvs || 0)) *
        100,
      verified:
        ((algodStatus.value.catchpointVerifiedKvs || 0) /
          (algodStatus.value.catchpointTotalKvs || 0)) *
        100,
    },
    {
      name: "Blocks",
      processed: 100,
      verified:
        ((algodStatus.value.catchpointAcquiredBlocks || 0) /
          (algodStatus.value.catchpointTotalBlocks || 0)) *
        100,
    },
  ];
});

async function updateReti() {
  try {
    if (!retiUpdate.value) return;
    loading.value = true;
    await store.api.post("reti/update");
    await getNodeStatus();
    store.setSnackbar("Reti Updated", "success");
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, "Update Reti"), "error");
  }
  loading.value = false;
}

async function updateValar() {
  try {
    if (!valarUpdate.value) return;
    loading.value = true;
    await store.api.post("valar/update");
    await getNodeStatus();
    store.setSnackbar("Valar Updated", "success");
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, "Update Valar"), "error");
  }
  loading.value = false;
}

// Fast catchup needs both a reachable catchpoint host and a reachable node,
// so report which of the two failed rather than a bare fetch error.
let catchupAt = 0;

async function startCatchup() {
  // Both the start-up wait and the status watchers can ask; one request will do.
  if (Date.now() - catchupAt < 30000) return;
  catchupAt = Date.now();
  try {
    await checkCatchup(algodStatus.value, props.name);
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, "Start fast catchup"), "error");
  }
}

// A new node starts at block 0. Fast catchup needn't wait for it to find peers
// and start syncing block by block; this also covers opening the page then.
watch(
  () => algodStatus.value?.lastRound === 0n && !algodStatus.value?.catchpoint,
  (fresh) => {
    if (fresh) startCatchup();
  }
);

watch(
  () => status.value,
  async (val, oldVal) => {
    if (val === "Syncing" && algodStatus.value) await startCatchup();
    if (oldVal === "Syncing") reloadPartDetails();
  }
);

function reloadPartDetails() {
  if (!partDetails.value) return;
  partDetails.value = undefined;
  store.refreshPart++;
  showReset.value = false;
}

const date = ref();
const mode = ref<"all" | "year" | "month" | "today" | "custom">("all");
const resetEntry = computed(() =>
  store.resetDates.find((rr) => rr.name === props.name)
);

const resetLabel = computed(() => {
  const e = resetEntry.value;
  if (!e?.date) return "All-Time";
  switch (e.mode) {
    case "year":
      return "This Year";
    case "month":
      return "This Month";
    case "today":
      return "Today";
    default:
      return `Since ${e.date}`;
  }
});

function showResetDialog() {
  const e = resetEntry.value;
  mode.value = !e?.date ? "all" : (e.mode ?? "custom");
  date.value = e?.date ?? new Date().toLocaleDateString();
  showReset.value = true;
}

function setResetDate() {
  let newDate: string | undefined;
  switch (mode.value) {
    case "all":
      newDate = undefined;
      break;
    case "custom":
      newDate = date.value || undefined;
      break;
    default:
      // year / month / today — store a snapshot of the boundary; it is
      // recomputed live on read via effectiveResetDate so the filter
      // refreshes with each block.
      newDate = effectiveResetDate({ date: "snapshot", mode: mode.value });
      break;
  }
  const idx = store.resetDates.findIndex((rr) => rr.name === props.name);
  if (!newDate) {
    if (idx >= 0) store.resetDates.splice(idx, 1);
  } else {
    const entry = {
      name: props.name,
      date: newDate,
      mode: mode.value === "custom" ? "custom" : mode.value,
    } as (typeof store.resetDates)[number];
    if (idx >= 0) store.resetDates[idx] = entry;
    else store.resetDates.push(entry);
  }
  localStorage.setItem("resetDates", JSON.stringify(store.resetDates));
  showReset.value = false;
  reloadPartDetails();
}
</script>

<style scoped>
.node {
  position: relative;
}
.node-progress {
  position: absolute;
  top: -14px;
  left: 0;
  right: 0;
}
.node-overview {
  display: grid;
  grid-template-columns: minmax(0, 300px) minmax(0, 1fr);
  gap: 24px;
  align-items: start;
}
.status-row {
  display: flex;
  align-items: center;
  gap: 12px;
  min-height: 44px;
  padding: 8px 14px;
  font-size: 13.5px;
}
.status-row + .status-row {
  border-top: 1px solid rgb(var(--v-theme-border));
}
.status-text {
  min-width: 0;
  margin-left: auto;
  padding-left: 12px;
  font-size: 13px;
  color: rgb(var(--v-theme-text-muted));
}
.status-toggle {
  cursor: pointer;
}
.status-toggle:hover,
.status-toggle:focus-visible {
  background: rgb(var(--v-theme-surface-selected));
  outline: none;
}
.status-chevron {
  margin: 0 -4px 0 -6px;
  color: rgb(var(--v-theme-icon));
}
.overview-info {
  font-size: 12px;
  font-weight: 400;
  letter-spacing: normal;
  text-transform: none;
  color: rgb(var(--v-theme-text-dim));
}
.status-link {
  color: rgb(var(--v-theme-primary));
  white-space: nowrap;
}
.overview-row {
  display: flex;
  align-items: center;
  gap: 10px;
  min-height: 44px;
  padding: 8px 16px;
  font-size: 13.5px;
}
.overview-row + .overview-row {
  border-top: 1px solid rgb(var(--v-theme-border));
}
.overview-value {
  margin-left: auto;
  font: 500 18px/1.2 var(--font-mono);
  letter-spacing: -0.02em;
  white-space: nowrap;
}
/* What to do about it, under the row it explains */
.status-row.status-hint {
  display: block;
  border-top: 0;
  padding-top: 0;
  padding-left: 36px;
  font-size: 12.5px;
  line-height: 1.5;
  color: rgb(var(--v-theme-text-muted));
}
.stats-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}
.stats-grid .stat-card {
  padding: 18px 20px 20px;
  gap: 10px;
}
.stats-grid .stat-value {
  font-size: 30px;
}
.reset-btn {
  --v-btn-height: 22px;
  font-size: 11px;
  font-weight: 400;
  padding-inline: 8px !important;
  border-radius: 6px;
}
.node-section {
  margin-top: 32px;
}
.catchup-row {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 12px 16px;
  font-size: 13.5px;
}
.catchup-row + .catchup-row {
  border-top: 1px solid rgb(var(--v-theme-border));
}
/* Below md the column beside Status is too narrow for 2x2 cards; stacked
   cards also get compact sizing so the column stays close to Status' height */
@media (max-width: 959.98px) {
  .stats-grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 10px;
  }
  .stats-grid .stat-card {
    padding: 14px 16px 16px;
    gap: 6px;
  }
  .stats-grid .stat-value {
    font-size: 24px;
  }
}
@media (max-width: 599.98px) {
  .node-overview {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
