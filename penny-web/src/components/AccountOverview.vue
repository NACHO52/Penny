<script setup lang="ts">
import { nextTick, onMounted, ref, watch } from "vue";
import { es } from "../locales/es";
import { useFieldValidation } from "../fieldValidation";
import { formatCurrency, type Account, type CurrencyCode } from "../account";
import { formatMovementDate } from "../movement";

const props = defineProps<{ showOverview: boolean; movementRevision: number; movementPath: (accountId: number) => string }>();
const emit = defineEmits<{
  "session-expired": [];
  "accounts-changed": [Account[] | null];
  "new-movement": [accountId: number];
  "view-movements": [event: MouseEvent, accountId: number];
  success: [message: string];
}>();
const text = es.account;
const comparisonPercent = new Intl.NumberFormat("es-AR", { style: "percent", maximumFractionDigits: 1 });
const accounts = ref<Account[] | null>(null);
const loading = ref(true);
const saving = ref(false);
const loadError = ref("");
const saveError = ref("");
const createDialog = ref<HTMLDialogElement>();
const name = ref("");
const currencyCode = ref<CurrencyCode>(1);
const initialBalance = ref("");
const renameDialog = ref<HTMLDialogElement>();
const renameAccountId = ref<number>();
const renameName = ref("");
const renameError = ref("");
const renameValidation = useFieldValidation({ "rename-account-name": es.validation.name });
const renaming = ref(false);

function formatBalanceDifference(difference: `${number}`, currencyCode: CurrencyCode) {
  return new Intl.NumberFormat("es-AR", {
    style: "currency", currency: text.currencies[currencyCode], currencyDisplay: "narrowSymbol", signDisplay: "exceptZero",
  }).format(difference);
}

onMounted(loadAccounts);
watch(() => props.movementRevision, loadAccounts);
watch(accounts, (value) => emit("accounts-changed", value));

async function loadAccounts() {
  loading.value = true;
  loadError.value = "";
  try {
    const response = await fetch("/account", { cache: "no-store" });
    if (response.status === 401) {
      emit("session-expired");
    } else if (response.ok) {
      accounts.value = await response.json();
    } else {
      loadError.value = text.loadError;
    }
  } catch {
    loadError.value = text.loadError;
  } finally {
    loading.value = false;
  }
}

function openCreate() {
  name.value = "";
  currencyCode.value = 1;
  initialBalance.value = "";
  saveError.value = "";
  createDialog.value?.showModal();
}

async function createAccount() {
  if (saving.value || !createDialog.value?.open) return;

  saving.value = true;
  saveError.value = "";
  try {
    const response = await fetch("/account", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        name: name.value.trim(),
        currencyCode: Number(currencyCode.value),
        initialBalance: initialBalance.value.replace(",", "."),
      }),
    });

    if (response.status === 401) {
      emit("session-expired");
    } else if (response.status === 400) {
      saveError.value = text.rejected;
    } else if (response.status === 409) {
      saveError.value = text.duplicateName;
    } else if (response.status === 201) {
      const account: Account = await response.json();
      accounts.value = [...(accounts.value ?? []), account];
      createDialog.value?.close();
      emit("success", text.created);
    } else {
      saveError.value = text.createError;
    }
  } catch {
    saveError.value = text.createError;
  } finally {
    saving.value = false;
  }
}

async function openRename(account: Account) {
  if (renaming.value || renameDialog.value?.open) return;

  renameAccountId.value = account.id;
  renameName.value = account.name;
  renameError.value = "";
  renameValidation.reset();
  await nextTick();
  renameDialog.value?.showModal();
}

async function renameAccount() {
  const accountId = renameAccountId.value;
  const newName = renameName.value.trim();
  if (accountId === undefined || !newName || renaming.value) return;

  renaming.value = true;
  renameError.value = "";
  try {
    const response = await fetch("/account/" + accountId, {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ name: newName }),
    });
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (response.status === 409) {
      renameValidation.errors["rename-account-name"] = text.duplicateName;
      return;
    }
    if (response.status === 404) {
      renameError.value = text.accountUnavailable;
      return;
    }
    if (response.status !== 204) throw new Error();

    accounts.value = accounts.value?.map((account) =>
      account.id === accountId ? { ...account, name: newName } : account,
    ) ?? null;
    renameDialog.value?.close();
    emit("success", text.renamed);
  } catch {
    renameError.value = text.renameError;
  } finally {
    renaming.value = false;
  }
}
</script>

<template>
  <section
    v-if="showOverview"
    :class="accounts?.length && !loadError && !loading ? 'account-overview' : 'account-panel'"
    aria-labelledby="account-title"
  >
    <div class="account-overview-heading">
      <h2 id="account-title">{{ accounts?.length === 0 && !loadError && !loading ? text.createTitle : text.title }}</h2>
      <button v-if="accounts && !loadError" class="auth-submit" type="button" @click="openCreate">
        {{ text.openCreate }}
      </button>
    </div>
    <p role="status">{{ loading ? text.loading : "" }}</p>

    <div v-if="loadError">
      <p class="auth-error" role="alert">{{ loadError }}</p>
      <button class="auth-submit" type="button" @click="loadAccounts">{{ text.retry }}</button>
    </div>

    <dialog
      ref="createDialog"
      class="app-dialog"
      aria-labelledby="create-account-title"
      @cancel="saving && $event.preventDefault()"
    >
      <h1 id="create-account-title">{{ text.openCreate }}</h1>
      <form class="auth-form" @submit.prevent="createAccount">
        <div class="auth-field">
          <label for="account-name">{{ text.name }}</label>
          <input id="account-name" v-model="name" name="name" pattern=".*\S.*" required autofocus :readonly="saving" />
        </div>

        <fieldset class="account-currencies" :disabled="saving">
          <legend>{{ text.currency }}</legend>
          <label v-for="(currency, code) in text.currencies" :key="code" :for="'currency-' + code">
            <input :id="'currency-' + code" v-model="currencyCode" type="radio" name="currencyCode" :value="code" required />
            {{ currency }}
          </label>
        </fieldset>

        <div class="auth-field">
          <label for="initial-balance">{{ text.initialBalance }}</label>
          <small id="balance-hint">{{ text.balanceHint }}</small>
          <input
            id="initial-balance"
            v-model="initialBalance"
            name="initialBalance"
            inputmode="decimal"
            pattern="-?[0-9]{1,16}([,.][0-9]{1,2})?"
            aria-describedby="balance-hint"
            required
            :readonly="saving"
          />
        </div>

        <p v-if="saveError" class="auth-error" role="alert">{{ saveError }}</p>
        <div class="app-dialog-actions">
          <button type="button" :disabled="saving" @click="createDialog?.close()">{{ text.cancel }}</button>
          <button class="auth-submit" type="submit" :disabled="saving">{{ saving ? text.creating : text.create }}</button>
        </div>
      </form>
    </dialog>

    <template v-if="!loadError && !loading && accounts">
      <div v-for="account in accounts" :key="account.id" class="account-summary">
        <div class="account-summary-balances">
          <div>
            <dl>
              <dt>{{ text.currentBalance }}</dt>
              <dd>{{ formatCurrency(account.currentBalance, account.currencyCode) }}</dd>
            </dl>
            <h3>{{ account.name }}</h3>
          </div>
          <div v-if="account.balanceComparison" class="account-balance-comparison">
            <span>{{ text.balanceComparedWith(formatMovementDate(account.balanceComparison.referenceDate)) }}</span>
            <div :class="{
              'account-balance-increase': Number(account.balanceComparison.difference) > 0,
              'account-balance-decrease': Number(account.balanceComparison.difference) < 0,
            }">
              <span v-if="Number(account.balanceComparison.difference) !== 0" aria-hidden="true" class="account-balance-arrow">
                {{ Number(account.balanceComparison.difference) > 0 ? '↑' : '↓' }}
              </span>
              <strong v-if="account.balanceComparison.ratio !== null">
                {{ comparisonPercent.format(account.balanceComparison.ratio) }}
              </strong>
              <strong :class="{ 'account-balance-difference': account.balanceComparison.ratio !== null }">
                {{ formatBalanceDifference(account.balanceComparison.difference, account.currencyCode) }}
              </strong>
            </div>
          </div>
        </div>
        <div class="account-actions">
          <button
            class="account-new-movement"
            type="button"
            :aria-label="es.movement.newForAccount(account.name)"
            @click="emit('new-movement', account.id)"
          >
            <span aria-hidden="true">+</span> {{ es.home.newMovement }}
          </button>
          <a
            class="account-movements-link"
            :href="movementPath(account.id)"
            :aria-label="text.viewMovementsFor(account.name)"
            @click="emit('view-movements', $event, account.id)"
          >{{ text.viewMovements }}</a>
          <button
            class="account-rename"
            type="button"
            :aria-label="text.editNamed(account.name)"
            @click="openRename(account)"
          >
            {{ text.editName }}
          </button>
        </div>
      </div>
    </template>
    <dialog
      ref="renameDialog"
      class="app-dialog"
      aria-labelledby="rename-account-title"
      @cancel="renaming && $event.preventDefault()"
    >
      <h1 id="rename-account-title">{{ text.editName }}</h1>
      <form class="auth-form" @submit.prevent="renameAccount" @invalid.capture.prevent="renameValidation.invalid" @input="renameValidation.clearValidError">
        <div class="auth-field">
          <label for="rename-account-name">{{ text.name }}</label>
          <input
            id="rename-account-name"
            v-model="renameName"
            name="name"
            pattern=".*\S.*"
            required
            autofocus
            :readonly="renaming"
            v-bind="renameValidation.attributes('rename-account-name')"
          />
          <p v-if="renameValidation.errors['rename-account-name']" id="rename-account-name-error" class="field-error" role="alert">
            {{ renameValidation.errors["rename-account-name"] }}
          </p>
        </div>
        <p v-if="renameError" class="auth-error" role="alert">{{ renameError }}</p>
        <div class="app-dialog-actions">
          <button type="button" :disabled="renaming" @click="renameDialog?.close()">{{ text.cancel }}</button>
          <button class="auth-submit" type="submit" :disabled="renaming">{{ renaming ? text.renaming : text.saveName }}</button>
        </div>
      </form>
    </dialog>
  </section>
  <slot v-else :accounts="accounts" :loading="loading" :load-error="loadError" :retry="loadAccounts" />
</template>
