export const ARR_KIND = {
    SONARR: 'sonarr',
    RADARR: 'radarr'
} as const

export type ArrKind = (typeof ARR_KIND)[keyof typeof ARR_KIND]

export interface IArrInstance {
    id: number
    kind: ArrKind
    name: string
    url: string
    defaultInclude: boolean
    settingsCompleted: boolean
    // The API key is write-only; the API only tells us whether one is stored.
    hasApiKey: boolean
}

export interface IArrInstanceRequest {
    kind: ArrKind
    name: string
    url: string
    // Plaintext key; omit or leave empty on update to keep the stored one.
    apiKey?: string
    defaultInclude: boolean
    settingsCompleted: boolean
}
