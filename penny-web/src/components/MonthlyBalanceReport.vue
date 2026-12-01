<script setup lang="ts">
import { computed, ref, watch } from "vue";
import type { Account } from "../account";
import { es } from "../locales/es";

type Amount = `${number}`;
type Month = {
  month: number;
  income: Amount;
  remainder: Amount;
  expense: Amount;
  expenseRatio: number | null;
  accumulatedBalance: Amount;
};

const props = defineProps<{ accounts: Account[] }>();
const emit = defineEmits<{ "session-expired": [] }>();
const text = es.monthlyBalance;
const reportText = es.report;
const metrics = ["income", "remainder", "expense", "expenseRatio", "accumulatedBalance"] as const;
const accountId = ref(props.accounts[0].id);
const year = ref<number | "">(new Date().getFullYear());
const filters = ref({ accountId: accountId.value, year: Number(year.value) });
const account = computed(() => props.accounts.find(item => item.id === filters.value.accountId));
const months = ref<Month[]>([]);
const loading = ref(true);
const loadError = ref(false);
const percent = new Intl.NumberFormat("es-AR", { style: "percent", maximumFractionDigits: 2 });
const gridAmount = new Intl.NumberFormat("es-AR", { style: "currency", currency: "ARS", currencyDisplay: "narrowSymbol" });
const chartAmount = new Intl.NumberFormat("es-AR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const axisAmount = new Intl.NumberFormat("es-AR", { notation: "compact", maximumFractionDigits: 3 });
const monthFormat = new Intl.DateTimeFormat("es-AR", { month: "long", timeZone: "UTC" });
const shortMonthFormat = new Intl.DateTimeFormat("es-AR", { month: "short", timeZone: "UTC" });
const monthDate = (month: number) => new Date(Date.UTC(2000, month - 1, 1));
const capitalize = (label: string) => label.charAt(0).toLocaleUpperCase("es-AR") + label.slice(1);
const monthName = (month: number) => capitalize(monthFormat.format(monthDate(month)));
const accumulatedDescription = computed(() => months.value.map(month =>
  `${monthName(month.month)}: ${chartAmount.format(month.accumulatedBalance)}`,
).join(", "));

function consult() {
  if (year.value === "" || !Number.isInteger(year.value) || year.value < 1 || year.value > 9999) return;
  filters.value = { accountId: accountId.value, year: year.value };
}

watch(filters, async (selected, _, onCleanup) => {
  const controller = new AbortController();
  onCleanup(() => controller.abort());
  months.value = [];
  loading.value = true;
  loadError.value = false;

  const query = new URLSearchParams({ accountId: String(selected.accountId), year: String(selected.year) });
  try {
    const response = await fetch(`/report/monthly-balance?${query}`, { cache: "no-store", signal: controller.signal });
    if (controller.signal.aborted) return;
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (!response.ok) throw new Error();
    const result: Month[] = await response.json();
    if (!controller.signal.aborted) months.value = result;
  } catch {
    if (!controller.signal.aborted) loadError.value = true;
  } finally {
    if (!controller.signal.aborted) loading.value = false;
  }
}, { immediate: true });

const left = 88;
const right = 588;
const top = 16;
const baseline = 206;
const barWidth = 14;

function chartScale(maximum: number, minimum = 0) {
  const roughStep = ((maximum - minimum) || 1) / 4;
  const magnitude = 10 ** Math.floor(Math.log10(roughStep));
  const step = Math.ceil(roughStep / magnitude) * magnitude;
  const firstTick = Math.floor(minimum / step);
  const lastTick = Math.max(firstTick + 4, Math.ceil(maximum / step));
  const lower = firstTick * step;
  const range = (lastTick - firstTick) * step;
  const y = (value: number) => baseline - (value - lower) / range * (baseline - top);
  const ticks = Array.from({ length: lastTick - firstTick + 1 }, (_, index) => {
    const value = (firstTick + index) * step;
    return { value, y: y(value) };
  });
  return { y, ticks };
}

const charts = computed(() => {
  const monthly = chartScale(Math.max(0, ...months.value.flatMap(month => [Number(month.income), Number(month.expense)])));
  const balances = months.value.map(month => Number(month.accumulatedBalance));
  const accumulated = chartScale(Math.max(0, ...balances), Math.min(0, ...balances));
  const points = months.value.map(month => ({
    ...month,
    label: monthName(month.month),
    axisLabel: capitalize(shortMonthFormat.format(monthDate(month.month))),
    x: left + (month.month - 0.5) * (right - left) / 12,
    incomeY: monthly.y(Number(month.income)),
    expenseY: monthly.y(Number(month.expense)),
    accumulatedY: accumulated.y(Number(month.accumulatedBalance)),
  }));
  return [
    { key: "comparison", title: text.comparison, ticks: monthly.ticks, points },
    { key: "accumulated", title: text.accumulatedBalance, ticks: accumulated.ticks, points },
  ];
});
</script>

<template>
  <div class="balance-report">
    <form class="movement-filters balance-filters" @submit.prevent="consult">
      <div class="movement-filter-field">
        <label for="balance-account">{{ reportText.account }}</label>
        <select id="balance-account" v-model="accountId">
          <option v-for="item in accounts" :key="item.id" :value="item.id">
            {{ item.name }} - {{ es.account.currencies[item.currencyCode] }}
          </option>
        </select>
      </div>
      <div class="movement-filter-field">
        <label for="balance-year">{{ reportText.year }}</label>
        <input id="balance-year" v-model.number="year" type="number" min="1" max="9999" required />
      </div>
      <button type="submit" class="auth-submit">{{ es.monthlyMovements.apply }}</button>
    </form>

    <p v-if="loading" role="status">{{ reportText.loading }}</p>
    <p v-else-if="loadError" class="auth-error" role="alert">{{ reportText.loadError }}</p>
    <template v-else-if="account && months.length">
      <div class="balance-panel balance-scroll balance-table" tabindex="0" role="region" aria-labelledby="balance-summary">
        <table>
          <caption id="balance-summary">{{ text.summary }} · {{ account.name }} · {{ filters.year }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ text.metric }}</th>
              <th v-for="month in months" :key="month.month" scope="col">{{ monthName(month.month) }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="metric in metrics" :key="metric">
              <th scope="row">{{ text[metric] }}</th>
              <td v-for="month in months" :key="month.month">
                <template v-if="metric === 'expenseRatio'">
                  {{ month.expenseRatio == null ? '—' : percent.format(month.expenseRatio) }}
                </template>
                <template v-else>{{ gridAmount.format(month[metric]) }}</template>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <div class="balance-charts">
        <figure v-for="chart in charts" :key="chart.key" class="balance-panel">
          <figcaption :id="`balance-${chart.key}`">
            {{ chart.title }}
          </figcaption>
          <ul v-if="chart.key === 'comparison'" class="balance-legend" role="list">
            <li><span class="income" aria-hidden="true"></span>{{ text.income }}</li>
            <li><span class="expense" aria-hidden="true"></span>{{ text.expense }}</li>
          </ul>
          <div class="balance-scroll" tabindex="0" role="region" :aria-labelledby="`balance-${chart.key}`">
            <svg viewBox="0 0 600 244" role="img" :aria-labelledby="`balance-${chart.key}`"
              :aria-describedby="chart.key === 'accumulated' ? 'balance-accumulated-values' : undefined">
              <desc v-if="chart.key === 'accumulated'" id="balance-accumulated-values">
                {{ accumulatedDescription }}
              </desc>
              <line :x1="left" :x2="left" :y1="top" :y2="baseline" />
              <g v-for="tick in chart.ticks" :key="tick.value">
                <line :x1="left" :x2="right" :y1="tick.y" :y2="tick.y" />
                <text :x="left - 12" :y="tick.y" text-anchor="end" dominant-baseline="middle">{{ axisAmount.format(tick.value) }}</text>
              </g>
              <path v-if="chart.key === 'accumulated'" class="balance-line"
                :d="chart.points.map((point, index) => `${index === 0 ? 'M' : 'L'} ${point.x} ${point.accumulatedY}`).join(' ')" />
              <g v-for="point in chart.points" :key="point.month">
                <template v-if="chart.key === 'comparison'">
                  <rect class="income" :x="point.x - barWidth - 2" :y="point.incomeY" :width="barWidth" :height="baseline - point.incomeY">
                    <title>{{ point.label }} · {{ text.income }} · {{ chartAmount.format(point.income) }}</title>
                  </rect>
                  <rect class="expense" :x="point.x + 2" :y="point.expenseY" :width="barWidth" :height="baseline - point.expenseY">
                    <title>{{ point.label }} · {{ text.expense }} · {{ chartAmount.format(point.expense) }}</title>
                  </rect>
                </template>
                <circle v-else class="balance-point" :cx="point.x" :cy="point.accumulatedY" r="4">
                  <title>{{ point.label }} · {{ chartAmount.format(point.accumulatedBalance) }}</title>
                </circle>
                <text :x="point.x" y="228" text-anchor="middle">{{ point.axisLabel }}</text>
              </g>
            </svg>
          </div>
        </figure>
      </div>
    </template>
  </div>
</template>

<style scoped>
.balance-report { min-inline-size: 0; }
.balance-filters .movement-filter-field { flex: 0 1 13rem; }
.balance-filters .movement-filter-field:nth-child(2) { flex-basis: 6rem; }
.balance-charts { display: flex; flex-wrap: wrap; gap: var(--space-md); }
.balance-charts figure { display: flex; flex-direction: column; flex: 1 1 26rem; min-inline-size: 0; margin: 0; }
.balance-charts .balance-scroll { margin-block-start: auto; }
.balance-panel {
  margin: 0 0 var(--space-md);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-control);
  background: var(--color-surface);
}
.balance-scroll { overflow-x: auto; }
.balance-table { overflow: auto; max-block-size: 70vh; }
.balance-scroll:focus-visible { outline: 2px solid var(--color-primary); outline-offset: -2px; }
table { inline-size: 100%; border-spacing: 0; white-space: nowrap; font-variant-numeric: tabular-nums; }
caption, figcaption { padding: var(--space-md); text-align: start; font-weight: 700; }
th, td { padding: 0.65rem 0.8rem; border-block-end: 1px solid var(--color-border); }
thead { position: sticky; inset-block-start: 0; z-index: 1; }
thead th { background: var(--color-canvas); }
tbody th, thead th:first-child { position: sticky; inset-inline-start: 0; text-align: start; background: var(--color-canvas); }
td { text-align: end; }
.balance-legend { display: flex; gap: var(--space-md); padding: 0 var(--space-md); margin: 0; list-style: none; }
.balance-legend li { display: flex; gap: var(--space-sm); align-items: center; }
.balance-legend span { inline-size: 0.75rem; block-size: 0.75rem; border-radius: 0.15rem; }
svg { display: block; inline-size: 100%; min-inline-size: 26rem; }
svg text { fill: var(--color-text-secondary); font-size: 16px; }
svg line { stroke: var(--color-border); }
.income { background: var(--color-income); fill: var(--color-income); }
.expense { background: var(--color-error); fill: var(--color-error); }
.balance-point { fill: var(--color-primary); }
.balance-line { fill: none; stroke: var(--color-primary); stroke-width: 2.5; }
</style>
