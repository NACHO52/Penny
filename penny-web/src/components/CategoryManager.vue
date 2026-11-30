<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from "vue";
import { es } from "../locales/es";
import { useFieldValidation } from "../fieldValidation";
import ActionIcon from "./ActionIcon.vue";
import CategoryColorPicker from "./CategoryColorPicker.vue";
import { categoryColors, categoryColorValue } from "../categoryColors";

type Subcategory = { id: number; name: string };
type Category = { id: number; name: string; color: number; subcategories: Subcategory[] };
type CategoryTarget = { category: Category; subcategory?: Subcategory };

const emit = defineEmits<{
  "session-expired": [];
  success: [message: string];
}>();
const text = es.category;
const categories = ref<Category[]>([]);
const createName = ref("");
const createColor = ref(0);
const parentId = ref<number>();
const createDialog = ref<HTMLDialogElement>();
const createParent = ref<Category>();
const createError = ref("");
const selectedCategory = computed(() => categories.value.find((category) => category.id === parentId.value));
const loading = ref(true);
const saving = ref(false);
const error = ref("");
const createValidation = useFieldValidation({
  "create-category-name": es.validation.name,
});
const deleteError = ref("");
const deleting = ref(false);
const deletionTarget = ref<CategoryTarget>();
const deleteDialog = ref<HTMLDialogElement>();
const deleteErrorButton = ref<HTMLButtonElement>();
const renameTarget = ref<CategoryTarget>();
const renameDialog = ref<HTMLDialogElement>();
const renameName = ref("");
const renameColor = ref(0);
const renameError = ref("");
const renameValidation = useFieldValidation({ "rename-name": es.validation.name });
const listHeading = ref<HTMLHeadingElement>();
const removalStatus = ref("");
const byName = new Intl.Collator("es-AR");

onMounted(loadCategories);

async function loadCategories() {
  loading.value = true;
  error.value = "";
  createValidation.reset();
  try {
    const response = await fetch("/category", { cache: "no-store" });
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (!response.ok) throw new Error();

    categories.value = await response.json();
    if (!selectedCategory.value) parentId.value = undefined;
  } catch {
    error.value = text.loadError;
  } finally {
    loading.value = false;
  }
}

async function createCategory() {
  const parent = createParent.value;
  const name = createName.value.trim();
  if (!name || loading.value || saving.value || deleting.value || error.value) return;

  saving.value = true;
  createValidation.reset();
  createError.value = "";
  removalStatus.value = "";
  try {
    const path = parent ? "/category/" + parent.id + "/subcategory" : "/category";
    const response = await fetch(path, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(parent ? { name } : { name, color: createColor.value }),
    });
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (response.status === 409) {
      createValidation.errors["create-category-name"] = parent ? text.duplicateSubcategory : text.duplicateCategory;
      return;
    }
    if (response.status !== 201) throw new Error();

    if (parent) {
      const subcategory: Subcategory = await response.json();
      parent.subcategories.push(subcategory);
      parent.subcategories.sort((first, second) => byName.compare(first.name, second.name));
    } else {
      const category: Category = await response.json();
      categories.value.push(category);
      categories.value.sort((first, second) => byName.compare(first.name, second.name));
      parentId.value = category.id;
    }
  } catch {
    createError.value = text.saveError;
    return;
  } finally {
    saving.value = false;
  }
  await nextTick();
  createDialog.value?.close();
  emit("success", parent ? text.subcategoryCreated : text.categoryCreated);
}

async function openCreate(parent?: Category) {
  if (saving.value || deleting.value || createDialog.value?.open) return;
  resetCreate();
  createParent.value = parent;
  if (!parent) {
    const usedColors = new Set(categories.value.map(category => category.color));
    createColor.value = Math.max(0, categoryColors.findIndex((_, index) => !usedColors.has(index)));
  }
  await nextTick();
  createDialog.value?.showModal();
}

function resetCreate() {
  createParent.value = undefined;
  createName.value = "";
  createError.value = "";
  createValidation.reset();
}

function selectCategory(id: number) {
  parentId.value = parentId.value === id ? undefined : id;
}

function itemPath({ category, subcategory }: CategoryTarget) {
  const categoryPath = "/category/" + category.id;
  return subcategory ? categoryPath + "/subcategory/" + subcategory.id : categoryPath;
}

async function openRename(category: Category, subcategory?: Subcategory) {
  if (saving.value || deleting.value || renameTarget.value) return;

  renameTarget.value = { category, subcategory };
  renameName.value = (subcategory ?? category).name;
  renameColor.value = category.color ?? 0;
  removalStatus.value = "";
  await nextTick();
  renameDialog.value?.showModal();
}

async function saveName() {
  const target = renameTarget.value;
  const name = renameName.value.trim();
  if (!target || !name || saving.value) return;

  saving.value = true;
  renameError.value = "";
  const { category, subcategory } = target;
  try {
    const response = await fetch(itemPath(target), {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(subcategory ? { name } : { name, color: renameColor.value }),
    });
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (response.status === 409) {
      renameValidation.errors["rename-name"] = subcategory ? text.duplicateSubcategory : text.duplicateCategory;
      return;
    }
    if (response.status === 404) {
      renameError.value = text.alreadyRemoved;
      return;
    }
    if (response.status !== 204) throw new Error();

    if (subcategory) {
      subcategory.name = name;
      category.subcategories.sort((first, second) => byName.compare(first.name, second.name));
    } else {
      category.name = name;
      category.color = renameColor.value;
      categories.value.sort((first, second) => byName.compare(first.name, second.name));
    }
    renameDialog.value?.close();
    emit("success", subcategory ? text.subcategoryRenamed : text.categoryRenamed);
  } catch {
    renameError.value = text.renameError;
  } finally {
    saving.value = false;
  }
}

function resetRename() {
  renameTarget.value = undefined;
  renameError.value = "";
  renameValidation.reset();
}

async function confirmDeletion(category: Category, subcategory?: Subcategory) {
  if (saving.value || deleting.value || deletionTarget.value) return;

  deleteError.value = "";
  removalStatus.value = "";
  deletionTarget.value = { category, subcategory };
  await nextTick();
  deleteDialog.value?.showModal();
}

async function finishDeletion() {
  const target = deletionTarget.value;
  if (!target || deleting.value || deleteError.value) return;

  const { category, subcategory } = target;
  deleting.value = true;

  try {
    const response = await fetch(itemPath(target), { method: "DELETE" });
    if (response.status === 401) {
      emit("session-expired");
      return;
    }
    if (response.status === 409) {
      const { code } = await response.json();
      deleteError.value = text.deleteConflicts[code as keyof typeof text.deleteConflicts] ?? text.deleteError;
      return;
    }
    if (response.status !== 204 && response.status !== 404) throw new Error();

    if (subcategory) {
      category.subcategories = category.subcategories.filter((item) => item.id !== subcategory.id);
    } else {
      if (parentId.value === category.id) selectCategory(category.id);
      categories.value = categories.value.filter((item) => item.id !== category.id);
    }
    deleteDialog.value?.close();
    await nextTick();
    listHeading.value?.focus();
    if (response.status === 404) {
      removalStatus.value = text.alreadyRemoved;
    } else {
      emit("success", subcategory ? text.subcategoryDeleted : text.categoryDeleted);
    }
  } catch {
    deleteError.value = text.deleteError;
  } finally {
    deleting.value = false;
    if (deleteError.value) {
      await nextTick();
      deleteErrorButton.value?.focus();
    }
  }
}

function resetDeletion() {
  deletionTarget.value = undefined;
  deleteError.value = "";
}

</script>

<template>
  <div class="category-manager">
    <p class="category-status" role="status">{{ loading ? text.loading : deleting ? text.deleting : saving ? text.saving : removalStatus }}</p>
    <div v-if="error">
      <p class="auth-error" role="alert">{{ error }}</p>
      <button class="auth-submit" type="button" @click="loadCategories">{{ text.retry }}</button>
    </div>

    <template v-else-if="!loading">
      <div class="category-toolbar">
        <p>{{ text.description }}</p>
        <button class="auth-submit" type="button" aria-haspopup="dialog" :disabled="saving || deleting" @click="openCreate()">
          <span aria-hidden="true">+</span> {{ text.newCategory }}
        </button>
      </div>
      <div class="category-layout">
        <section class="category-list" aria-labelledby="category-list-title">
          <header class="category-list-heading">
            <h2 id="category-list-title" ref="listHeading" tabindex="-1">{{ text.list }}</h2>
            <span>{{ text.count(categories.length) }}</span>
          </header>
          <p v-if="!categories.length" class="category-empty">{{ text.empty }}</p>
          <article v-for="category in categories" :key="category.id">
            <div class="category-row-actions">
            <button
              class="category-row"
              type="button"
              :aria-expanded="parentId === category.id"
              :aria-controls="'category-' + category.id"
              :disabled="saving || deleting"
              @click="selectCategory(category.id)"
            >
              <span class="category-marker" :style="{ backgroundColor: categoryColorValue(category.color) }" aria-hidden="true"></span>
              <span><strong>{{ category.name }}</strong><small>{{ text.subcategoryCount(category.subcategories.length) }}</small></span>
              <span class="category-disclosure" aria-hidden="true">{{ parentId === category.id ? "−" : "+" }}</span>
            </button>
              <div class="category-item-actions">
                <button class="category-edit" type="button" :aria-label="text.editNamed(category.name)" :disabled="saving || deleting" @click="openRename(category)">
                  <ActionIcon action="edit" />
                </button>
                <button class="category-delete" type="button" :aria-label="text.deleteNamed(category.name)" :disabled="saving || deleting" @click="confirmDeletion(category)">
                  <ActionIcon action="delete" />
                </button>
              </div>
            </div>
            <div v-show="parentId === category.id" :id="'category-' + category.id" class="category-children">
              <ul v-if="category.subcategories.length">
                <li v-for="subcategory in category.subcategories" :key="subcategory.id">
                  <span>{{ subcategory.name }}</span>
                  <div class="category-item-actions">
                    <button class="category-edit" type="button" :aria-label="text.editNamed(subcategory.name)" :disabled="saving || deleting" @click="openRename(category, subcategory)">
                      <ActionIcon action="edit" />
                    </button>
                    <button class="category-delete" type="button" :aria-label="text.deleteNamed(subcategory.name)" :disabled="saving || deleting" @click="confirmDeletion(category, subcategory)">
                      <ActionIcon action="delete" />
                    </button>
                  </div>
                </li>
              </ul>
              <button
                class="category-add"
                type="button"
                aria-haspopup="dialog"
                :disabled="saving || deleting"
                @click="openCreate(category)"
              >
                <span aria-hidden="true">+</span> {{ text.newSubcategory }}
              </button>
            </div>
          </article>
        </section>
        <section v-if="selectedCategory" class="account-panel category-preview">
          <span class="category-marker" :style="{ backgroundColor: categoryColorValue(selectedCategory.color) }" aria-hidden="true"></span>
          <div>
            <h2>{{ selectedCategory.name }}</h2>
            <p>{{ text.subcategoryCount(selectedCategory.subcategories.length) }}</p>
          </div>
        </section>
      </div>
    </template>
    <dialog
      ref="createDialog"
      class="app-dialog"
      aria-labelledby="create-category-title"
      :aria-describedby="createParent ? 'create-category-parent' : undefined"
      @cancel="saving && $event.preventDefault()"
      @close="resetCreate"
    >
      <h1 id="create-category-title">{{ createParent ? text.newSubcategory : text.newCategory }}</h1>
      <p v-if="createParent" id="create-category-parent">{{ text.subcategoryParent(createParent.name) }}</p>
      <form
        class="auth-form"
        @submit.prevent="createCategory"
        @invalid.capture.prevent="createValidation.invalid"
        @input="createValidation.clearValidError"
      >
        <div class="auth-field">
          <label for="create-category-name">{{ createParent ? text.subcategoryName : text.categoryName }}</label>
          <input id="create-category-name" v-model="createName" name="name" pattern=".*\S.*" required autofocus :readonly="saving" v-bind="createValidation.attributes('create-category-name')" />
          <p v-if="createValidation.errors['create-category-name']" id="create-category-name-error" class="field-error" role="alert">
            {{ createValidation.errors["create-category-name"] }}
          </p>
        </div>
        <CategoryColorPicker v-if="!createParent" v-model="createColor" name="create-category-color" :disabled="saving" />
        <p v-if="createError" class="auth-error" role="alert">{{ createError }}</p>
        <div class="app-dialog-actions">
          <button type="button" :disabled="saving" @click="createDialog?.close()">{{ text.cancel }}</button>
          <button class="auth-submit" type="submit" :disabled="saving">
            {{ saving ? text.saving : createParent ? text.createSubcategory : text.createCategory }}
          </button>
        </div>
      </form>
    </dialog>
    <dialog
      ref="deleteDialog"
      class="app-dialog"
      aria-labelledby="delete-category-title"
      aria-describedby="delete-category-description"
      @cancel="deleting && $event.preventDefault()"
      @close="resetDeletion"
    >
      <h1 id="delete-category-title">
        {{ deleteError ? text.deleteFailed : deletionTarget?.subcategory ? text.deleteSubcategory : text.deleteCategory }}
      </h1>
      <p id="delete-category-description">
        {{ deleteError || text.deleteConfirmation(deletionTarget?.subcategory?.name ?? deletionTarget?.category.name ?? "") }}
      </p>
      <form v-if="deleteError" method="dialog" class="app-dialog-actions">
        <button ref="deleteErrorButton" class="auth-submit" type="submit" aria-describedby="delete-category-description">
          {{ text.close }}
        </button>
      </form>
      <form v-else class="app-dialog-actions" @submit.prevent="finishDeletion">
        <button type="button" autofocus :disabled="deleting" @click="deleteDialog?.close()">{{ text.cancel }}</button>
        <button class="category-delete-confirm" type="submit" :disabled="deleting">
          {{ deleting ? text.deleting : text.delete }}
        </button>
      </form>
    </dialog>
    <dialog
      ref="renameDialog"
      class="app-dialog"
      aria-labelledby="rename-category-title"
      @cancel="saving && $event.preventDefault()"
      @close="resetRename"
    >
      <h1 id="rename-category-title">
        {{ renameTarget?.subcategory ? text.renameSubcategory : text.renameCategory }}
      </h1>
      <form class="auth-form" @submit.prevent="saveName" @invalid.capture.prevent="renameValidation.invalid" @input="renameValidation.clearValidError">
        <div class="auth-field">
          <label for="rename-name">{{ renameTarget?.subcategory ? text.subcategoryName : text.categoryName }}</label>
          <input id="rename-name" v-model="renameName" name="name" pattern=".*\S.*" required autofocus :readonly="saving" v-bind="renameValidation.attributes('rename-name')" />
          <p v-if="renameValidation.errors['rename-name']" id="rename-name-error" class="field-error" role="alert">
            {{ renameValidation.errors["rename-name"] }}
          </p>
        </div>
        <CategoryColorPicker v-if="!renameTarget?.subcategory" v-model="renameColor" name="edit-category-color" :disabled="saving" />
        <p v-if="renameError" class="auth-error" role="alert">{{ renameError }}</p>
        <div class="app-dialog-actions">
          <button type="button" :disabled="saving" @click="renameDialog?.close()">{{ text.cancel }}</button>
          <button class="auth-submit" type="submit" :disabled="saving">{{ saving ? text.saving : text.saveName }}</button>
        </div>
      </form>
    </dialog>
  </div>
</template>
