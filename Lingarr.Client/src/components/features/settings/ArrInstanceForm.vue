<template>
    <div class="border-accent/40 space-y-3 rounded-md border p-4">
        <div class="flex items-center justify-between">
            <span class="text-primary-content font-semibold">
                {{ isCreate ? `New ${kindLabel} instance` : instance?.name }}
            </span>
        </div>

        <InputComponent
            v-model="name"
            :debounce="0"
            label="Name"
            placeholder="e.g. Main, 4K, Anime" />

        <InputComponent
            v-model="url"
            :debounce="0"
            :validation-type="INPUT_VALIDATION_TYPE.URL"
            label="Address"
            :placeholder="
                kind === ARR_KIND.SONARR ? 'http://localhost:8989' : 'http://localhost:7878'
            "
            error-message="Please enter a valid URL (e.g., http://localhost:8989 or https://example.com)"
            @update:validation="(val: boolean) => (urlValid = val)" />

        <InputComponent
            v-model="apiKey"
            :debounce="0"
            :type="INPUT_TYPE.PASSWORD"
            label="API key"
            :placeholder="
                isCreate ? '' : instance?.hasApiKey ? '•••••••• (leave blank to keep current)' : ''
            " />

        <ToggleButton v-model="defaultInclude">
            <span class="text-primary-content text-sm font-medium">
                Include new imports by default
            </span>
        </ToggleButton>

        <p v-if="errorMessage" class="text-sm text-red-500">{{ errorMessage }}</p>

        <div class="flex justify-end gap-2 pt-1">
            <ButtonComponent v-if="isCreate" variant="ghost" size="sm" @click="emit('cancel')">
                Cancel
            </ButtonComponent>
            <ButtonComponent v-else variant="ghost" size="sm" @click="emit('delete')">
                Delete
            </ButtonComponent>
            <ButtonComponent
                variant="primary"
                size="sm"
                :disabled="!canSave"
                :loading="saving"
                @click="save">
                {{ isCreate ? 'Add' : 'Save' }}
            </ButtonComponent>
        </div>
    </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import services from '@/services'
import {
    ARR_KIND,
    ArrKind,
    IArrInstance,
    IArrInstanceRequest,
    INPUT_TYPE,
    INPUT_VALIDATION_TYPE
} from '@/ts'
import InputComponent from '@/components/common/InputComponent.vue'
import ToggleButton from '@/components/common/ToggleButton.vue'
import ButtonComponent from '@/components/common/ButtonComponent.vue'

const props = defineProps<{
    instance: IArrInstance | null
    kind: ArrKind
}>()

const emit = defineEmits<{
    (e: 'saved'): void
    (e: 'delete'): void
    (e: 'cancel'): void
}>()

const isCreate = computed(() => props.instance === null)
const kindLabel = computed(() => (props.kind === ARR_KIND.SONARR ? 'Sonarr' : 'Radarr'))

const name = ref(props.instance?.name ?? '')
const url = ref(props.instance?.url ?? '')
const apiKey = ref('')
const defaultInclude = ref(props.instance?.defaultInclude ?? true)
// A non-empty stored URL is assumed valid until edited; an empty one (a freshly seeded default
// instance) must be filled before saving, so Save stays disabled until a valid URL is entered.
const urlValid = ref((props.instance?.url ?? '') !== '')

const saving = ref(false)
const errorMessage = ref('')

const canSave = computed(() => {
    const nameOk = name.value.trim().length > 0
    const urlOk = urlValid.value
    // A key is required to create an instance and to make a keyless one usable; when editing an
    // instance that already has a stored key, an empty field keeps it.
    const keyOk = isCreate.value || !props.instance?.hasApiKey ? apiKey.value.length > 0 : true
    return nameOk && urlOk && keyOk
})

async function save(): Promise<void> {
    if (!canSave.value || saving.value) return
    saving.value = true
    errorMessage.value = ''
    try {
        const request: IArrInstanceRequest = {
            kind: props.kind,
            name: name.value.trim(),
            url: url.value.replace(/\/+$/, ''),
            defaultInclude: defaultInclude.value,
            settingsCompleted: props.instance?.settingsCompleted ?? true
        }
        if (apiKey.value) {
            request.apiKey = apiKey.value
        }

        if (isCreate.value) {
            await services.arrInstance.create(request)
        } else {
            await services.arrInstance.update(props.instance!.id, request)
        }

        apiKey.value = ''
        emit('saved')
    } catch {
        errorMessage.value = 'Could not save the instance. Check the address and API key.'
    } finally {
        saving.value = false
    }
}
</script>
