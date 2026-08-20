import { AxiosError, AxiosResponse, AxiosStatic } from 'axios'
import { ArrKind, IArrInstance, IArrInstanceRequest, IArrInstanceService } from '@/ts'

const service = (http: AxiosStatic, resource = '/api/instances'): IArrInstanceService => ({
    list(kind?: ArrKind): Promise<IArrInstance[]> {
        return new Promise((resolve, reject) => {
            http.get(kind ? `${resource}?kind=${kind}` : resource)
                .then((response: AxiosResponse<IArrInstance[]>) => resolve(response.data))
                .catch((error: AxiosError) => reject(error.response))
        })
    },
    get(id: number): Promise<IArrInstance> {
        return new Promise((resolve, reject) => {
            http.get(`${resource}/${id}`)
                .then((response: AxiosResponse<IArrInstance>) => resolve(response.data))
                .catch((error: AxiosError) => reject(error.response))
        })
    },
    create(request: IArrInstanceRequest): Promise<IArrInstance> {
        return new Promise((resolve, reject) => {
            http.post(resource, request)
                .then((response: AxiosResponse<IArrInstance>) => resolve(response.data))
                .catch((error: AxiosError) => reject(error.response))
        })
    },
    update(id: number, request: IArrInstanceRequest): Promise<IArrInstance> {
        return new Promise((resolve, reject) => {
            http.put(`${resource}/${id}`, request)
                .then((response: AxiosResponse<IArrInstance>) => resolve(response.data))
                .catch((error: AxiosError) => reject(error.response))
        })
    },
    remove(id: number): Promise<void> {
        return new Promise((resolve, reject) => {
            http.delete(`${resource}/${id}`)
                .then(() => resolve())
                .catch((error: AxiosError) => reject(error.response))
        })
    }
})

export const arrInstanceService = (axios: AxiosStatic): IArrInstanceService => {
    return service(axios)
}
