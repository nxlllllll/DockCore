package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.AppResult

internal interface IApiClient {
    suspend fun <TResponse> get(
        route: String,
        responseType: ApiType<TResponse>
    ): AppResult<TResponse>

    suspend fun <TRequest, TResponse> post(
        route: String,
        body: TRequest,
        bodyType: ApiType<TRequest>,
        responseType: ApiType<TResponse>
    ): AppResult<TResponse>
}

internal suspend inline fun <reified TResponse> IApiClient.get(route: String): AppResult<TResponse> {
    return get(route = route, responseType = ApiType.of<TResponse>())
}

internal suspend inline fun <reified TRequest, reified TResponse> IApiClient.post(
    route: String,
    body: TRequest
): AppResult<TResponse> {
    return post(
        route = route,
        body = body,
        bodyType = ApiType.of<TRequest>(),
        responseType = ApiType.of<TResponse>()
    )
}
