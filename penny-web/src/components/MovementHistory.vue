<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { formatCurrency, type Account } from "../account";
import ActionIcon from "./ActionIcon.vue";
import DataGrid, { type GridColumn, type SortDirection } from "./DataGrid.vue";
import { es } from "../locales/es";
import type { Movement } from "../movement";

type Column = "category" | "subcategory" | "date" | "description" | "amount" | "actions";
type MovementRow = Movement & { categoryName: string | null; subcategoryName: string | null };
type MovementPage = {
  items: { movement: Movement; categoryName: string | null; subcategoryName: string | null }[];
  page: number;
  totalCount: number;
};
type Category = { id: number; name: string; subcategories: { id: number; name: string }[] };

const props = defineProps<{ accounts: Account[]; accountId?: number }>();
const emit = defineEmits<{
  "session-expired": [];
  "new-movement": [accountId: number];
  "edit-movement": [accountId: number, movement: Movement];
  "account-selected": [accountId: number];
}>();
const text = es.movement;
const filterText = text.filters;
const emptyFilters = { categoryId: "", subcategoryId: "", dateFrom: "", dateTo: "" };
const draftFilters = ref({ ...emptyFilters });
const appliedFilters = ref({ ...emptyFilters });
const categories = ref<Category[]>([]);
const categoryLoadError = ref(false);
const categoryRetry = ref(0);
const subcategories = computed(() => categories.value.find(
  category => String(category.id) === draftFilters.value.categoryId,
)?.subcategories ?? []);
const hasFilters = computed(() => Object.values(appliedFilters.value).some(Boolean));
const invalidDateRange = computed(() => {
  const { dateFrom, dateTo } = draftFilters.value;
  return !!dateFrom && !!dateTo && dateFrom > dateTo;
});
const account = computed(() =>
  props.accounts.find((item) => item.id === props.accountId) ?? props.accounts[0],
);
const columns: GridColumn<Column>[] = [
  { key: "category", label: text.category, sortable: true },
  { key: "subcategory", label: text.subcategory, sortable: true },
  { key: "date", label: text.date, sortable: true },
  { key: "description", label: text.description, sortable: true, rowHeader: true },
  { key: "amount", label: text.amount, sortable: true, className: "movement-amount" },
  { key: "actions", label: "" },
];
const movements = ref<MovementRow[]>([]);
const pageSize = 25;
const requestedPage = ref(1);
const page = ref(1);
const totalCount = ref(0);
const sort = ref<Column>("date");
const direction = ref<SortDirection>("desc");
const loading = ref(true);
const error = ref(false);
const retry = ref(0);
const dateFormat = new Intl.DateTimeFormat("es-AR", { timeZone: "UTC" });
const amountFormat = new Intl.NumberFormat("es-AR", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

function changeSort(column: Column, nextDirection: SortDirection) {
  sort.value = column;
  direction.value = nextDirection;
  requestedPage.value = 1;
}

function applyFilters() {
  if (invalidDateRange.value) return;

  requestedPage.value = 1;
  appliedFilters.value = { ...draftFilters.value };
}

function clearFilters() {
  draftFilters.value = { ...emptyFilters };
  applyFilters();
}

watch(categoryRetry, async (_, __, onCleanup) => {
  const controller = new AbortController();
  onCleanup(() => controller.abort());
  categoryLoadError.value = false;

  try {
    const response = await fetch("/category", { cache: "no-store", signal: controller.signal });
    if (controller.signal.aborted) return;
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (!response.ok) throw new Error();

    const categoryList: Category[] = await response.json();
    if (!controller.signal.aborted) categories.value = categoryList;
  } catch {
    if (!controller.signal.aborted) categoryLoadError.value = true;
  }
}, { immediate: true });

const accountId = computed(() => account.value?.id);
watch(accountId, () => {
  requestedPage.value = 1;
  page.value = 1;
  totalCount.value = 0;
}, { flush: "sync" });

watch([accountId, requestedPage, sort, direction, appliedFilters, retry], async ([selectedAccount, nextPage, column, order, filters], _, onCleanup) => {
  if (!selectedAccount) return;

  const controller = new AbortController();
  onCleanup(() => controller.abort());
  loading.value = true;
  error.value = false;
  movements.value = [];

  try {
    const query = new URLSearchParams({
      accountId: String(selectedAccount),
      page: String(nextPage),
      pageSize: String(pageSize),
      sort: column,
      direction: order,
    });
    for (const [key, value] of Object.entries(filters)) {
      if (value) query.set(key, value);
    }
    const response = await fetch(`/movement?${query}`, {
      cache: "no-store",
      signal: controller.signal,
    });
    if (controller.signal.aborted) return;
    if (response.status === 401) {
      emit("session-expired");
    } else if (response.ok) {
      const result: MovementPage = await response.json();
      if (controller.signal.aborted) return;
      movements.value = result.items.map(({ movement, categoryName, subcategoryName }) => ({
        ...movement, categoryName, subcategoryName,
      }));
      page.value = result.page;
      totalCount.value = result.totalCount;
    } else {
      error.value = true;
    }
  } catch {
    if (!controller.signal.aborted) error.value = true;
  } finally {
    if (!controller.signal.aborted) loading.value = false;
  }
}, { immediate: true });
</script>

<template>
  <div v-if="account">
    <div class="movement-toolbar">
      <div class="movement-account">
        <label for="movement-account">{{ text.account }}</label>
        <select
          id="movement-account"
          :value="account.id"
          @change="emit('account-selected', Number(($event.target as HTMLSelectElement).value))"
        >
          <option v-for="item in accounts" :key="item.id" :value="item.id">{{ item.name }}</option>
        </select>
      </div>
      <button
        class="home-new-movement"
        type="button"
        :aria-label="text.newForAccount(account.name)"
        @click="emit('new-movement', account.id)"
      >
        <span aria-hidden="true">+</span> {{ text.newTitle }}
      </button>
    </div>

    <div class="movement-history-heading">
      <h2 id="movement-history-title">{{ text.history }}</h2>
      <p>
        {{ es.account.currentBalance }}
        <strong>{{ formatCurrency(account.currentBalance, account.currencyCode) }}</strong>
      </p>
    </div>

    <form class="movement-filters" :aria-label="filterText.title" @submit.prevent="applyFilters">
      <div class="movement-filter-field">
        <label for="movement-filter-category">{{ text.category }}</label>
        <select id="movement-filter-category" v-model="draftFilters.categoryId" @change="draftFilters.subcategoryId = ''">
          <option value="">{{ filterText.allCategories }}</option>
          <option v-for="category in categories" :key="category.id" :value="String(category.id)">{{ category.name }}</option>
        </select>
      </div>
      <div class="movement-filter-field">
        <label for="movement-filter-subcategory">{{ text.subcategory }}</label>
        <select id="movement-filter-subcategory" v-model="draftFilters.subcategoryId" :disabled="!draftFilters.categoryId">
          <option value="">{{ filterText.allSubcategories }}</option>
          <option value="0">{{ text.otherSubcategory }}</option>
          <option v-for="subcategory in subcategories" :key="subcategory.id" :value="String(subcategory.id)">{{ subcategory.name }}</option>
        </select>
      </div>
      <div class="movement-filter-field">
        <label for="movement-filter-from">{{ filterText.dateFrom }}</label>
        <input id="movement-filter-from" v-model="draftFilters.dateFrom" type="date" :max="draftFilters.dateTo || '9999-12-31'" />
      </div>
      <div class="movement-filter-field">
        <label for="movement-filter-to">{{ filterText.dateTo }}</label>
        <input id="movement-filter-to" v-model="draftFilters.dateTo" type="date" :min="draftFilters.dateFrom || undefined" max="9999-12-31" />
      </div>
      <div class="movement-filter-actions">
        <button class="auth-submit" type="submit">{{ filterText.apply }}</button>
        <button type="button" @click="clearFilters">{{ filterText.clear }}</button>
      </div>
      <div v-if="categoryLoadError" class="movement-filter-error">
        <p class="auth-error" role="alert">{{ filterText.categoriesUnavailable }}</p>
        <button type="button" @click="categoryRetry++">{{ text.retry }}</button>
      </div>
    </form>

    <DataGrid
      labelled-by="movement-history-title"
      :columns="columns"
      :rows="movements"
      :total-count="totalCount"
      :page="page"
      :page-size="pageSize"
      :sort="sort"
      :direction="direction"
      :loading="loading"
      @sort-change="changeSort"
      @page-change="requestedPage = $event"
    >
      <template #cell="{ row, column }">
        <template v-if="column === 'category'">{{ row.categoryName ?? "—" }}</template>
        <template v-else-if="column === 'subcategory'">{{ row.subcategoryName ?? "—" }}</template>
        <time v-else-if="column === 'date'" :datetime="row.movementDate">
          {{ dateFormat.format(new Date(row.movementDate)) }}
        </time>
        <template v-else-if="column === 'description'">{{ row.description }}</template>
        <span v-else-if="column === 'amount'" :class="row.type === 1 ? 'movement-income' : 'movement-expense'">
          {{ row.type === 1 ? "+" : "−" }} $ {{ amountFormat.format(row.amount) }}
        </span>
        <button
          v-else
          class="movement-edit"
          type="button"
          :aria-label="text.editMovement(row.description)"
          @click="emit('edit-movement', account.id, row)"
        >
          <ActionIcon action="edit" />
        </button>
      </template>
      <template #status>
        <p v-if="loading" role="status">{{ text.loading }}</p>
        <template v-else-if="error">
          <p class="auth-error" role="alert">{{ text.loadError }}</p>
          <button class="auth-submit" type="button" @click="retry++">{{ text.retry }}</button>
        </template>
        <p v-else role="status">{{ hasFilters ? filterText.noResults : text.empty }}</p>
      </template>
    </DataGrid>
  </div>
</template>
