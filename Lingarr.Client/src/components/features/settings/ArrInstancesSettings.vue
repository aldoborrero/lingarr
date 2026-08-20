<template>
    <CardComponent title="Integrations">
        <template #description>
            Manage the Sonarr and Radarr instances Lingarr syncs from. You can add more than one of
            each.
        </template>
        <template #content>
            <!-- Sonarr -->
            <section class="flex flex-col space-y-2">
                <span class="font-semibold">Sonarr instances</span>
                <p
                    v-if="!loading && !sonarrInstances.length && !addingSonarr"
                    class="text-secondary-content/70 text-sm">
                    No Sonarr instances configured yet.
                </p>
                <ArrInstanceForm
                    v-for="instance in sonarrInstances"
                    :key="instance.id"
                    :instance="instance"
                    :kind="ARR_KIND.SONARR"
                    @saved="reload"
                    @delete="confirmTarget = instance" />
                <ArrInstanceForm
                    v-if="addingSonarr"
                    :instance="null"
                    :kind="ARR_KIND.SONARR"
                    @saved="onAdded"
                    @cancel="addingSonarr = false" />
                <ButtonComponent
                    v-if="!addingSonarr"
                    variant="secondary"
                    size="sm"
                    @click="addingSonarr = true">
                    Add Sonarr instance
                </ButtonComponent>
            </section>

            <!-- Radarr -->
            <section class="flex flex-col space-y-2">
                <span class="font-semibold">Radarr instances</span>
                <p
                    v-if="!loading && !radarrInstances.length && !addingRadarr"
                    class="text-secondary-content/70 text-sm">
                    No Radarr instances configured yet.
                </p>
                <ArrInstanceForm
                    v-for="instance in radarrInstances"
                    :key="instance.id"
                    :instance="instance"
                    :kind="ARR_KIND.RADARR"
                    @saved="reload"
                    @delete="confirmTarget = instance" />
                <ArrInstanceForm
                    v-if="addingRadarr"
                    :instance="null"
                    :kind="ARR_KIND.RADARR"
                    @saved="onAdded"
                    @cancel="addingRadarr = false" />
                <ButtonComponent
                    v-if="!addingRadarr"
                    variant="secondary"
                    size="sm"
                    @click="addingRadarr = true">
                    Add Radarr instance
                </ButtonComponent>
            </section>

            <div>
                No media visible? Try reindexing by starting a sync task
                <router-link to="/settings/tasks" class="underline">here</router-link>
            </div>

            <ConfirmDialog
                :open="confirmTarget !== null"
                title="Delete instance"
                :message="`Delete '${confirmTarget?.name}'? The media synced from it will be removed from Lingarr.`"
                confirm-label="Delete"
                :loading="deleting"
                @confirm="deleteInstance"
                @cancel="confirmTarget = null" />
        </template>
    </CardComponent>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import services from '@/services'
import { ARR_KIND, IArrInstance } from '@/ts'
import CardComponent from '@/components/common/CardComponent.vue'
import ButtonComponent from '@/components/common/ButtonComponent.vue'
import ConfirmDialog from '@/components/common/ConfirmDialog.vue'
import ArrInstanceForm from '@/components/features/settings/ArrInstanceForm.vue'

const instances = ref<IArrInstance[]>([])
const loading = ref(true)
const addingSonarr = ref(false)
const addingRadarr = ref(false)
const confirmTarget = ref<IArrInstance | null>(null)
const deleting = ref(false)

const sonarrInstances = computed(() =>
    instances.value.filter((instance) => instance.kind === ARR_KIND.SONARR)
)
const radarrInstances = computed(() =>
    instances.value.filter((instance) => instance.kind === ARR_KIND.RADARR)
)

async function reload(): Promise<void> {
    loading.value = true
    try {
        instances.value = await services.arrInstance.list()
    } finally {
        loading.value = false
    }
}

function onAdded(): void {
    addingSonarr.value = false
    addingRadarr.value = false
    void reload()
}

async function deleteInstance(): Promise<void> {
    if (confirmTarget.value === null) return
    deleting.value = true
    try {
        await services.arrInstance.remove(confirmTarget.value.id)
        confirmTarget.value = null
        await reload()
    } finally {
        deleting.value = false
    }
}

onMounted(reload)
</script>
