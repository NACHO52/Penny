<script lang="ts">
export type SortDirection = "asc" | "desc";

export type GridColumn<TKey extends string> = {
  key: TKey;
  label: string;
  sortable?: boolean;
  rowHeader?: boolean;
  className?: string;
};
</script>

<script setup lang="ts" generic="TRow extends { id: number | string }, TKey extends string">
import { computed } from "vue";
import { es } from "../locales/es";

const props = defineProps<{
  labelledBy: string;
  columns: readonly GridColumn<TKey>[];
  rows: readonly TRow[];
  totalCount?: number;
  page?: number;
  pageSize?: number;
  sort: TKey;
  direction: SortDirection;
  loading: boolean;
}>();

const emit = defineEmits<{
  "sort-change": [column: TKey, direction: SortDirection];
  "page-change": [page: number];
}>();

defineSlots<{
  cell(props: { row: TRow; column: TKey }): unknown;
  status(): unknown;
}>();

const text = es.grid;
const currentPage = computed(() => props.page ?? 1);
const pageCount = computed(() => props.totalCount === undefined || !props.pageSize
  ? 1
  : Math.max(1, Math.ceil(props.totalCount / props.pageSize)));

function changePage(page: number) {
  if (!props.loading && page >= 1 && page <= pageCount.value) {
    emit("page-change", page);
  }
}
</script>

<template>
  <div class="data-grid" :aria-busy="loading">
    <div class="data-grid-scroll" tabindex="0" role="region" :aria-labelledby="labelledBy">
      <table :aria-labelledby="labelledBy">
        <thead>
          <tr>
            <th
              v-for="column in columns"
              :key="column.key"
              scope="col"
              :class="column.className"
              :aria-sort="column.sortable && sort === column.key ? (direction === 'asc' ? 'ascending' : 'descending') : undefined"
            >
              <button
                v-if="column.sortable"
                class="data-grid-sort"
                type="button"
                @click="emit('sort-change', column.key, sort === column.key && direction === 'asc' ? 'desc' : 'asc')"
              >
                {{ column.label }}
                <span aria-hidden="true">{{ sort === column.key ? (direction === 'asc' ? '↑' : '↓') : '↕' }}</span>
              </button>
              <template v-else>{{ column.label }}</template>
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="row in rows" :key="row.id">
            <component
              :is="column.rowHeader ? 'th' : 'td'"
              v-for="column in columns"
              :key="column.key"
              :scope="column.rowHeader ? 'row' : undefined"
              :class="column.className"
            >
              <slot name="cell" :row="row" :column="column.key" />
            </component>
          </tr>
          <tr v-if="!rows.length">
            <td :colspan="columns.length" class="data-grid-status"><slot name="status" /></td>
          </tr>
        </tbody>
      </table>
    </div>
    <nav v-if="pageCount > 1" class="data-grid-pages" :aria-label="text.pagination">
      <button type="button" :aria-disabled="loading || currentPage <= 1" @click="changePage(currentPage - 1)">{{ text.previous }}</button>
      <span role="status">{{ text.pageOf(currentPage, pageCount) }}</span>
      <button type="button" :aria-disabled="loading || currentPage >= pageCount" @click="changePage(currentPage + 1)">{{ text.next }}</button>
    </nav>
  </div>
</template>
