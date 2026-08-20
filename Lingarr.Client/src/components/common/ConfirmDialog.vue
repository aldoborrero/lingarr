<template>
    <Teleport to="body">
        <Transition
            enter-active-class="transition ease-out duration-150"
            enter-from-class="opacity-0"
            enter-to-class="opacity-100"
            leave-active-class="transition ease-in duration-100"
            leave-from-class="opacity-100"
            leave-to-class="opacity-0">
            <div
                v-if="open"
                class="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4"
                @click.self="emit('cancel')">
                <div
                    class="from-secondary to-tertiary w-full max-w-md rounded-md bg-linear-to-br p-6 shadow-lg">
                    <h3 class="text-primary-content text-lg font-semibold">{{ title }}</h3>
                    <p class="text-secondary-content/80 mt-2 text-sm">{{ message }}</p>
                    <div class="mt-6 flex justify-end gap-3">
                        <ButtonComponent variant="ghost" size="sm" @click="emit('cancel')">
                            {{ cancelLabel }}
                        </ButtonComponent>
                        <ButtonComponent
                            variant="primary"
                            size="sm"
                            :loading="loading"
                            @click="emit('confirm')">
                            {{ confirmLabel }}
                        </ButtonComponent>
                    </div>
                </div>
            </div>
        </Transition>
    </Teleport>
</template>

<script setup lang="ts">
import ButtonComponent from '@/components/common/ButtonComponent.vue'

withDefaults(
    defineProps<{
        open: boolean
        title: string
        message: string
        confirmLabel?: string
        cancelLabel?: string
        loading?: boolean
    }>(),
    {
        confirmLabel: 'Confirm',
        cancelLabel: 'Cancel',
        loading: false
    }
)

const emit = defineEmits<{
    (e: 'confirm'): void
    (e: 'cancel'): void
}>()
</script>
