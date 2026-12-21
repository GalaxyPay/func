<template>
  <v-dialog v-model="show" max-width="600">
    <v-card>
      <v-card-title class="d-flex">
        Settings
        <v-spacer />
        <v-icon :icon="mdiClose" @click="show = false" />
      </v-card-title>
      <div class="settings-body">
        <div class="group">
          <div class="set-row">
            <div class="set-title">Password</div>
            <div class="set-desc">Required to control this node</div>
            <div class="set-actions">
              <v-btn
                variant="outlined"
                size="small"
                @click="showPassword = true"
              >
                Change
              </v-btn>
              <v-btn variant="outlined" size="small" @click="store.signOut()">
                Sign Out
              </v-btn>
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">FUNC Version</div>
            <div class="set-desc">
              <span class="font-mono">{{ appVersion }}</span>
              <span class="ver-sep">·</span>
              <span v-if="updatingFunc">Updating…</span>
              <span v-else-if="funcCheckFailed"
                >Couldn't check for updates</span
              >
              <span v-else-if="!funcLatest">Checking for updates…</span>
              <span v-else-if="store.funcUpdateAvailable" class="text-warning">
                <span class="font-mono">{{ funcLatest }}</span> available
              </span>
              <span v-else class="ver-ok">
                <v-icon :icon="mdiCheckCircle" size="12" color="success" />
                Up to date
              </span>
            </div>
            <div class="set-actions">
              <v-btn
                v-if="store.funcUpdateAvailable || updatingFunc"
                color="warning"
                variant="flat"
                size="small"
                :loading="updatingFunc"
                @click="updateFunc()"
              >
                Update
              </v-btn>
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">Node Version</div>
            <div class="set-desc">
              <span class="font-mono">{{ store.goalVersion?.installed }}</span>
              <template v-if="store.goalVersion?.latest">
                <span class="ver-sep">·</span>
                <span v-if="store.downloading">Updating…</span>
                <span
                  v-else-if="store.nodeUpdateAvailable"
                  class="text-warning"
                >
                  <span class="font-mono">{{ store.goalVersion.latest }}</span>
                  available{{
                    externalManager === "manual"
                      ? " (update manually)"
                      : externalManager
                        ? ` via ${externalManager}`
                        : ""
                  }}
                </span>
                <span v-else class="ver-ok">
                  <v-icon :icon="mdiCheckCircle" size="12" color="success" />
                  Up to date
                </span>
              </template>
              <div v-if="store.goalVersion?.unsupported" class="text-error">
                {{ store.goalVersion.unsupported }}. Update the node or it will
                stall.
              </div>
            </div>
            <div class="set-actions">
              <Releases @release="updateNode" v-if="store.manualNodeVersions" />
              <v-btn
                v-else-if="
                  (store.nodeUpdateAvailable && externalManager !== 'manual') ||
                  store.downloading
                "
                color="warning"
                variant="flat"
                size="small"
                :loading="store.downloading"
                @click="updateNodeLatest()"
              >
                Update
              </v-btn>
            </div>
          </div>
          <div v-if="updates && !store.nodeAdopted" class="set-row">
            <div class="set-title">Node Updates</div>
            <div class="set-desc">
              <span
                v-if="updates.mode === 'auto' && updates.lastError"
                class="text-error"
              >
                Last update failed: {{ updates.lastError }}
              </span>
              <span v-else>{{ updateModes[updates.mode].desc }}</span>
            </div>
            <div class="set-actions">
              <v-btn-toggle
                :model-value="updates.mode"
                @update:model-value="setUpdateMode"
                :disabled="settingMode || store.downloading"
                mandatory
                divided
                density="compact"
                variant="outlined"
                class="mode"
              >
                <v-btn
                  v-for="(m, key) in updateModes"
                  :key="key"
                  :value="key"
                  size="x-small"
                >
                  {{ m.title }}
                </v-btn>
              </v-btn-toggle>
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">Diagnostics</div>
            <div class="set-desc">
              Troubleshooting info to share with support
            </div>
            <div class="set-actions">
              <v-btn
                variant="outlined"
                size="small"
                :loading="loadingDiagnostics === 'copy'"
                :disabled="!!loadingDiagnostics"
                @click="copyDiagnostics()"
              >
                Copy
              </v-btn>
              <v-btn
                variant="outlined"
                size="small"
                :loading="loadingDiagnostics === 'download'"
                :disabled="!!loadingDiagnostics"
                @click="downloadDiagnostics()"
              >
                Download
              </v-btn>
            </div>
          </div>
        </div>
        <div class="group">
          <div v-if="notifications?.tray" class="set-row">
            <div class="set-title">Notify on Blocks Created</div>
            <div class="set-desc">
              Desktop alert when this node creates a block{{
                store.showNetworks ? " (Voi not included)" : ""
              }}
            </div>
            <div class="set-actions">
              <v-switch
                :model-value="notifications.blocks"
                :disabled="settingNotifications"
                @click.prevent="setBlockNotifications(!notifications.blocks)"
              />
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">Show Machine Name</div>
            <div class="set-desc">In App Bar</div>
            <div class="set-actions">
              <v-switch
                v-model="store.showMachineName"
                @click.prevent="setShowMachineName(!store.showMachineName)"
              />
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">Show Advanced Details</div>
            <div class="set-desc">Node health charts and peers</div>
            <div class="set-actions">
              <v-switch
                v-model="store.showAdvanced"
                @click.prevent="setShowAdvanced(!store.showAdvanced)"
              />
            </div>
          </div>
          <div class="set-row">
            <div class="set-title">Show Alternative Networks</div>
            <div class="set-actions">
              <v-switch
                v-model="store.showNetworks"
                @click.prevent="setShowNetworks(!store.showNetworks)"
              />
            </div>
          </div>
        </div>
      </div>
    </v-card>
    <v-dialog v-model="showPassword" max-width="480">
      <v-card>
        <v-form ref="passwordForm" @submit.prevent="changePassword()">
          <v-card-title>Change Password</v-card-title>
          <v-card-text>
            <input
              type="text"
              name="username"
              autocomplete="username"
              :value="username"
              hidden
              readonly
            />
            <v-text-field
              v-model="currentPassword"
              label="Current Password"
              type="password"
              autocomplete="current-password"
              :rules="[required]"
              :error-messages="passwordError"
              @update:model-value="passwordError = ''"
            />
            <v-text-field
              v-model="newPassword"
              label="New Password"
              type="password"
              autocomplete="new-password"
              :rules="[required, minLength]"
              hint="At least 8 characters"
              persistent-hint
              class="mb-2"
            />
            <v-text-field
              v-model="confirmPassword"
              label="Confirm New Password"
              type="password"
              autocomplete="new-password"
              :rules="[required, matches]"
            />
            <div class="footnote mt-2">
              Every other browser and device will be signed out.
            </div>
          </v-card-text>
          <v-card-actions>
            <v-btn
              text="Cancel"
              variant="outlined"
              @click="showPassword = false"
            />
            <v-btn
              type="submit"
              text="Change"
              color="primary"
              variant="flat"
              :loading="changingPassword"
            />
          </v-card-actions>
        </v-form>
      </v-card>
    </v-dialog>
  </v-dialog>
</template>

<script lang="ts" setup>
import { DEFAULT_NETWORK } from "@/data";
import { NodeUpdateMode, UpdateInfo } from "@/types";
import { copyToClipboard, errorMessage } from "@/utils";
import { mdiCheckCircle, mdiClose } from "@mdi/js";
import { NetworkId, useNetwork } from "@txnlab/use-wallet-vue";

const props = defineProps({ visible: { type: Boolean, required: true } });
const emit = defineEmits(["close"]);

const store = useAppStore();
const { activeNetwork, setActiveNetwork } = useNetwork();

const show = computed({
  get() {
    return props.visible;
  },
  set(val) {
    if (!val) {
      emit("close");
    }
  },
});

const appVersion = __APP_VERSION__;
const funcLatest = ref();
const funcCheckFailed = ref(false);

const showPassword = ref(false);
const passwordForm = ref();
const currentPassword = ref("");
const newPassword = ref("");
const confirmPassword = ref("");
const passwordError = ref("");
const changingPassword = ref(false);
const username = `FUNC (${location.hostname})`;
const required = (v: string) => !!v || "Required";
const minLength = (v: string) =>
  (v?.length ?? 0) >= 8 || "At least 8 characters";
const matches = (v: string) =>
  v === newPassword.value || "Passwords do not match";

async function changePassword() {
  const { valid } = await passwordForm.value.validate();
  if (!valid) return;
  changingPassword.value = true;
  try {
    const { data } = await store.api.put("auth/password", {
      currentPassword: currentPassword.value,
      newPassword: newPassword.value,
    });
    // The change signs out every session; keep this one on the new token.
    store.setApiToken(data.token);
    showPassword.value = false;
    currentPassword.value = newPassword.value = confirmPassword.value = "";
    store.setSnackbar("Password changed", "success");
  } catch (err: any) {
    if (err?.response?.status === 401) {
      passwordError.value = "Current password is incorrect";
    } else {
      store.setSnackbar(errorMessage(err, "Change password"), "error");
    }
  }
  changingPassword.value = false;
}
// The service's support snapshot, plus what only the browser knows: the UI
// version it is running (a stale cached UI shows up here) and the browser.
const loadingDiagnostics = ref<"copy" | "download">();

async function fetchDiagnostics(action: "copy" | "download") {
  loadingDiagnostics.value = action;
  try {
    const { data } = await store.api.get("func/diagnostics");
    const report = {
      ui: { version: appVersion, userAgent: navigator.userAgent },
      ...data,
    };
    return JSON.stringify(report, null, 2);
  } catch (err: any) {
    store.setSnackbar(errorMessage(err, "Getting diagnostics"), "error");
  } finally {
    loadingDiagnostics.value = undefined;
  }
}

async function copyDiagnostics() {
  const text = await fetchDiagnostics("copy");
  if (text) await copyToClipboard(text, "Diagnostics copied");
}

async function downloadDiagnostics() {
  const text = await fetchDiagnostics("download");
  if (!text) return;
  const url = URL.createObjectURL(
    new Blob([text + "\n"], { type: "application/json" })
  );
  const link = document.createElement("a");
  link.href = url;
  link.download = `func-diagnostics-${new Date().toISOString().slice(0, 10)}.json`;
  link.click();
  URL.revokeObjectURL(url);
}

const updatingFunc = computed(() => store.funcUpdating);
let init = false;

// apt, rpm, brew, updater or manual when the node is an adopted existing node;
// those update only to the latest version, with the node's own installer.
const externalManager = computed(() =>
  store.nodeAdopted ? store.goalVersion?.manager : undefined
);

onBeforeMount(async () => {
  if (activeNetwork.value !== DEFAULT_NETWORK) setShowNetworks(true);
  await getVersion();
});

// Read each time the dialog opens: it mounts before sign-in, and a FUNC or
// node release can come out while the dashboard stays open.
watch(
  () => props.visible,
  (val) => {
    if (val) {
      getNotifications();
      getFuncVersion(true);
      refreshNodeVersion();
    }
  }
);

// Skipped while an install runs: getVersion is already polling for its end.
async function refreshNodeVersion() {
  if (store.downloading || store.goalVersion?.installing) return;
  try {
    await store.refreshGoalVersion(true);
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, "Check for node updates"), "error");
  }
}

// Optional desktop notifications, raised by the tray / menu-bar helper. The
// service keeps the setting so every user's helper on this machine follows it.
const notifications = ref<{ blocks: boolean; tray: boolean }>();
const settingNotifications = ref(false);

async function getNotifications() {
  try {
    const { data } = await store.api.get("func/notifications");
    notifications.value = data;
  } catch (err: any) {
    // The row stays hidden; the setting is optional.
    console.error(err);
  }
}

async function setBlockNotifications(blocks: boolean) {
  settingNotifications.value = true;
  try {
    const { data } = await store.api.put("func/notifications", { blocks });
    notifications.value = data;
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(
      errorMessage(err, "Save block notification setting"),
      "error"
    );
  }
  settingNotifications.value = false;
}

const updates = computed(() => store.goalVersion?.updates);
const updateModes: Record<NodeUpdateMode, { title: string; desc: string }> = {
  auto: { title: "Auto", desc: "Installs new versions when they're released" },
  notify: {
    title: "Notify",
    desc: "Alerts you when a new version is released",
  },
  manual: {
    title: "Manual",
    desc: "Stays on the version you select, without update alerts",
  },
};
const settingMode = ref(false);

async function setUpdateMode(mode: NodeUpdateMode) {
  settingMode.value = true;
  try {
    await store.setNodeUpdateMode(mode);
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, "Set node updates"), "error");
  }
  settingMode.value = false;
}

// The service checks GitHub (cached, shared with the tray); null means it
// hasn't been able to reach it yet. refresh skips the cache, so a release
// shows as soon as the dialog opens.
async function getFuncVersion(refresh = false) {
  try {
    const { data } = await store.api.get<UpdateInfo | null>("func/version", {
      params: refresh ? { refresh: true } : undefined,
    });
    if (data?.latest) {
      funcLatest.value = data.latest;
      store.funcUpdateAvailable = data.available;
      funcCheckFailed.value = false;
    } else funcCheckFailed.value = true;
  } catch (err: any) {
    funcCheckFailed.value = true;
    console.error(err);
    store.setSnackbar(errorMessage(err, "Check for FUNC updates"), "error");
  }
}

async function getVersion() {
  await getFuncVersion();

  try {
    await store.refreshGoalVersion();
    if (store.goalVersion?.installed) store.ready = true;
    else if (store.goalVersion?.installing) {
      // First-run setup (or another tab) is already installing; check back
      // rather than starting a second install.
      setTimeout(getVersion, 3000);
    } else {
      if (!init) {
        init = true;
        updateNodeLatest(true);
      }
    }
  } catch (err: any) {
    store.ready = true;
    console.error(err);
    store.setSnackbar(errorMessage(err, "Get installed node version"), "error");
  }
}

async function updateFunc() {
  if (!confirm("Are you sure you want to update FUNC to the latest version?"))
    return;
  try {
    store.funcUpdating = true;
    const started = (await store.api.get("func/started")).data;
    try {
      await store.api.post("func/update");
    } catch (err: any) {
      // The installer can stop the service before it answers; that's the
      // update starting, not failing. The poll below tells which.
      const status = err?.response?.status;
      if (status && ![502, 503, 504].includes(status)) throw err;
    }
    store.setSnackbar(
      "Updating FUNC - this page will reload when complete",
      "info",
      -1
    );
    // The installer restarts the service; poll until its process start
    // time changes (restarts too fast to be caught as downtime), then reload.
    const start = Date.now();
    const interval = setInterval(async () => {
      if (Date.now() - start > 2 * 60 * 1000) {
        clearInterval(interval);
        store.funcUpdating = false;
        store.setSnackbar("FUNC update timed out", "error");
        return;
      }
      try {
        const { data } = await store.api.get("func/started");
        if (data !== started) {
          clearInterval(interval);
          location.reload();
        }
      } catch {
        // service is down mid-update; keep waiting
      }
    }, 1000);
  } catch (err: any) {
    store.funcUpdating = false;
    console.error(err);
    store.setSnackbar(errorMessage(err, "Update FUNC"), "error");
  }
}

async function updateNodeLatest(bypass = false) {
  if (
    !bypass &&
    !confirm("Are you sure you want to update your node to the latest version?")
  )
    return;
  await updateNode("latest", true);
}

async function updateNode(release: string, bypass = false) {
  if (
    !bypass &&
    !confirm(`Are you sure you want to update your node to ${release}?`)
  )
    return;
  try {
    store.downloading = true;
    await store.api.post("goal/update", { name: release });
    await getVersion();
    store.refreshStatus++;
  } catch (err: any) {
    console.error(err);
    store.setSnackbar(errorMessage(err, `Update node to ${release}`), "error");
  }
  store.downloading = false;
}

function setShowAdvanced(val: boolean) {
  store.showAdvanced = val;
  localStorage.setItem("showAdvanced", val.toString());
}

async function setShowNetworks(val: boolean) {
  store.showNetworks = val;
  localStorage.setItem("showNetworks", val.toString());
  if (!val) setActiveNetwork(DEFAULT_NETWORK as NetworkId);
}

async function setShowMachineName(val: boolean) {
  store.showMachineName = val;
  localStorage.setItem("showMachineName", val.toString());
}
</script>

<style scoped>
.settings-body {
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 10px 24px 24px;
}
.settings-body .group {
  background: rgb(var(--v-theme-background));
}
.set-row {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  grid-template-areas:
    "title actions"
    "desc actions";
  align-items: center;
  column-gap: 16px;
  min-height: 60px;
  padding: 12px 16px;
}
.set-row:not(:has(.set-desc)) {
  grid-template-areas: "title actions";
}
.set-row + .set-row {
  border-top: 1px solid rgb(var(--v-theme-border));
}
.set-title {
  grid-area: title;
  font-size: 14px;
}
.set-desc {
  grid-area: desc;
  margin-top: 2px;
  font-size: 12px;
  line-height: 1.45;
  color: rgb(var(--v-theme-text-dim));
}
.set-actions {
  grid-area: actions;
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 6px;
}
.ver-sep {
  margin: 0 6px;
}
.ver-ok {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}
.mode {
  height: 26px;
}
.mode .v-btn {
  min-width: 0;
  padding: 0 10px;
  font-size: 11.5px;
  letter-spacing: normal;
}
.set-actions :deep(.v-switch) {
  flex: none;
}
</style>
