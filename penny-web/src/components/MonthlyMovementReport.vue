<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { formatCurrency, type Account } from "../account";
import { categoryColorValue } from "../categoryColors";
import { es } from "../locales/es";
import { formatMovementDate, type Movement } from "../movement";
import DataGrid, { type GridColumn, type SortDirection } from "./DataGrid.vue";

type Column = "category" | "subcategory" | "date" | "description" | "amount";
type Amount = `${number}`;
type Report = {
  items: { movement: Movement; categoryName: string | null; subcategoryName: string | null }[];
  expensesByCategory?: { categoryId: number | null; name: string | null; color: number | null; total: Amount }[];
  incomeTotal: Amount;
  expenseTotal?: Amount;
  expenseChange: Amount | null;
  expenseChangeRatio: number | null;
};

const props = defineProps<{ accounts: Account[]; initialAccountId?: number }>();
const emit = defineEmits<{ "session-expired": [] }>();
const text = es.monthlyMovements;
const reportText = es.report;
const movementText = es.movement;
const now = new Date();
const accountId = ref(props.accounts.find(account => account.id === props.initialAccountId)?.id ?? props.accounts[0].id);
const year = ref<number | "">(now.getFullYear());
const month = ref(now.getMonth() + 1);
const filters = ref({ accountId: accountId.value, year: now.getFullYear(), month: month.value });
const account = computed(() => props.accounts.find(item => item.id === filters.value.accountId));
const retry = ref(0);
const report = ref<Report>();
const loading = ref(true);
const error = ref(false);
const sort = ref<Column>("date");
const direction = ref<SortDirection>("asc");
const monthFormat = new Intl.DateTimeFormat("es-AR", { month: "long", timeZone: "UTC" });
const percentFormat = new Intl.NumberFormat("es-AR", {
  style: "percent", signDisplay: "exceptZero", maximumFractionDigits: 2,
});
const months = Array.from({ length: 12 }, (_, index) => ({
  number: index + 1,
  name: monthFormat.format(new Date(Date.UTC(2000, index, 1))),
}));
const collator = new Intl.Collator("es-AR", { numeric: true, sensitivity: "base" });
const categoryExpenses = computed(() => {
  const expenses = report.value?.expensesByCategory ?? [];
  const maximum = Number(expenses[0]?.total ?? 0);
  return expenses.map(expense => ({
    ...expense,
    width: maximum > 0 ? Number(expense.total) / maximum * 100 + "%" : "0%",
  }));
});
const textFields = { category: "categoryName", subcategory: "subcategoryName", description: "description" } as const;
const columns: GridColumn<Column>[] = [
  { key: "category", label: movementText.category, sortable: true },
  { key: "subcategory", label: movementText.subcategory, sortable: true },
  { key: "date", label: movementText.date, sortable: true },
  { key: "description", label: movementText.description, sortable: true, rowHeader: true },
  { key: "amount", label: movementText.amount, sortable: true, className: "movement-amount" },
];

const rows = computed(() => (report.value?.items ?? []).map(({ movement, categoryName, subcategoryName }) => ({
  ...movement,
  categoryName,
  subcategoryName: subcategoryName ?? (movement.type === 2 && movement.subcategoryId === null ? movementText.otherSubcategory : null),
  signedCents: BigInt(movement.exactAmount.replace(".", "")) * (movement.type === 1 ? 1n : -1n),
})));
const expenseTotal = computed<Amount>(() => {
  const total = report.value?.expenseTotal;
  if (total != null && Number.isFinite(Number(total))) return total;

  const cents = rows.value.reduce((sum, row) => row.type === 2 ? sum - row.signedCents : sum, 0n);
  const digits = cents.toString().padStart(3, "0");
  return `${digits.slice(0, -2)}.${digits.slice(-2)}` as Amount;
});
const sortedRows = computed(() => {
  const column = sort.value;
  const order = direction.value === "asc" ? 1 : -1;
  return [...rows.value].sort((a, b) => {
    if (column === "date") {
      if (a.movementDate === b.movementDate) return a.type - b.type;
      return (a.movementDate < b.movementDate ? -1 : 1) * order;
    }
    if (column === "amount") {
      return (a.signedCents < b.signedCents ? -1 : Number(a.signedCents > b.signedCents)) * order;
    }
    const field = textFields[column];
    return collator.compare(a[field] ?? "", b[field] ?? "") * order;
  });
});

function changeSort(column: Column, nextDirection: SortDirection) {
  sort.value = column;
  direction.value = nextDirection;
}

function applyFilters() {
  if (year.value === "" || !Number.isInteger(year.value) || year.value < 1 || year.value > 9999) return;
  filters.value = { accountId: accountId.value, year: year.value, month: month.value };
}

function displayAmount(value: Amount) {
  return account.value && formatCurrency(value, account.value.currencyCode);
}

const expenseChangeText = computed(() => {
  const change = report.value?.expenseChange;
  if (change == null) return text.noPreviousMonth;
  if (Number(change) === 0) return text.noExpenseChange;

  const amount = (Number(change) > 0 ? "+" : "") + displayAmount(change);
  const ratio = report.value?.expenseChangeRatio;
  return ratio == null ? amount : `${amount} (${percentFormat.format(ratio)})`;
});

watch([filters, retry], async ([selected], _, onCleanup) => {
  const controller = new AbortController();
  onCleanup(() => controller.abort());
  report.value = undefined;
  loading.value = true;
  error.value = false;
  const query = new URLSearchParams({
    accountId: String(selected.accountId),
    year: String(selected.year),
    month: String(selected.month),
  });
  try {
    const response = await fetch(`/report/monthly-movements?${query}`, { cache: "no-store", signal: controller.signal });
    if (controller.signal.aborted) return;
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (!response.ok) throw new Error();
    const result: Report = await response.json();
    if (!controller.signal.aborted) report.value = result;
  } catch {
    if (!controller.signal.aborted) error.value = true;
  } finally {
    if (!controller.signal.aborted) loading.value = false;
  }
}, { immediate: true });
</script>

<template>
  <div class="monthly-movement-report">
    <form class="monthly-movement-filters movement-filters" @submit.prevent="applyFilters">
      <div class="movement-filter-field">
        <label for="monthly-movement-account">{{ reportText.account }}</label>
        <select id="monthly-movement-account" v-model="accountId">
          <option v-for="item in accounts" :key="item.id" :value="item.id">{{ item.name }}</option>
        </select>
      </div>
      <div class="movement-filter-field">
        <label for="monthly-movement-year">{{ reportText.year }}</label>
        <input id="monthly-movement-year" v-model.number="year" type="number" min="1" max="9999" required />
      </div>
      <div class="movement-filter-field">
        <label for="monthly-movement-month">{{ text.month }}</label>
        <select id="monthly-movement-month" v-model="month">
          <option v-for="item in months" :key="item.number" :value="item.number">{{ item.name }}</option>
        </select>
      </div>
      <button class="auth-submit" type="submit">{{ text.apply }}</button>
    </form>

    <dl v-if="report" class="monthly-movement-totals">
      <div><dt>{{ text.incomeTotal }}</dt><dd>{{ displayAmount(report.incomeTotal) }}</dd></div>
      <div><dt>{{ text.expenseTotal }}</dt><dd>{{ displayAmount(expenseTotal) }}</dd></div>
      <div><dt>{{ text.expenseChange }}</dt><dd>{{ expenseChangeText }}</dd></div>
    </dl>

    <details v-show="report?.expensesByCategory" class="monthly-report-panel category-expense-chart" open>
      <summary>{{ text.expensesByCategory }}</summary>
      <ul v-if="categoryExpenses.length" role="list">
        <li v-for="expense in categoryExpenses" :key="expense.categoryId ?? 'uncategorized'">
          <div class="category-expense-label">
            <span>{{ expense.name ?? text.uncategorized }}</span>
            <strong>{{ displayAmount(expense.total) }}</strong>
          </div>
          <div class="category-expense-track" aria-hidden="true">
            <span :style="{ inlineSize: expense.width, '--category-color': categoryColorValue(expense.color) }"></span>
          </div>
        </li>
      </ul>
      <p v-else>{{ text.noExpenses }}</p>
    </details>

    <details class="monthly-report-panel" open>
      <summary id="monthly-movement-table-title">{{ es.home.movements }}</summary>
      <DataGrid
        labelled-by="monthly-movement-table-title"
        :columns="columns"
        :rows="sortedRows"
        :sort="sort"
        :direction="direction"
        :loading="loading"
        @sort-change="changeSort"
      >
        <template #cell="{ row, column }">
          <template v-if="column === 'category'">{{ row.categoryName ?? "—" }}</template>
          <template v-else-if="column === 'subcategory'">{{ row.subcategoryName ?? "—" }}</template>
          <time v-else-if="column === 'date'" :datetime="row.movementDate">
            {{ formatMovementDate(row.movementDate) }}
          </time>
          <template v-else-if="column === 'description'">{{ row.description }}</template>
          <span v-else :class="row.type === 1 ? 'movement-income' : 'movement-expense'">
            {{ row.type === 1 ? "+" : "−" }} {{ displayAmount(row.exactAmount as Amount) }}
          </span>
        </template>
        <template #status>
          <p v-if="loading" role="status">{{ reportText.loading }}</p>
          <template v-else-if="error">
            <p class="auth-error" role="alert">{{ reportText.loadError }}</p>
            <button class="auth-submit" type="button" @click="retry++">{{ reportText.retry }}</button>
          </template>
          <p v-else role="status">{{ text.empty }}</p>
        </template>
      </DataGrid>
    </details>
  </div>
</template>
