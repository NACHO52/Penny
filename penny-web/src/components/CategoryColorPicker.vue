<script setup lang="ts">
import { categoryColors } from "../categoryColors";
import { es } from "../locales/es";

defineProps<{ name: string; disabled: boolean }>();
const selected = defineModel<number>({ required: true });
</script>

<template>
  <fieldset class="category-color-picker" :disabled="disabled">
    <legend>{{ es.category.color }}</legend>
    <div class="category-color-options">
      <label v-for="(color, index) in categoryColors" :key="color.value">
        <input v-model="selected" type="radio" :name="name" :value="index" :aria-label="color.name" />
        <span class="category-color-swatch" :style="{ backgroundColor: color.value }" aria-hidden="true"></span>
      </label>
    </div>
  </fieldset>
</template>
