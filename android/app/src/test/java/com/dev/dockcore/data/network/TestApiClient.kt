package com.dev.dockcore.data.network

import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.MockRequestHandler
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope

internal const val BASE_URL: String = "http://10.0.2.2:5000/dockcore"

internal suspend fun TestScope.withClient(handler: MockRequestHandler, test: suspend (IApiClient) -> Unit) {
    HttpClient(MockEngine) {
        configureApiClient()
        engine { addHandler(handler) }
    }.use { client ->
        val api: IApiClient = KtorApiClient(
            client = client,
            apiBaseUrl = BASE_URL,
            decodingDispatcher = StandardTestDispatcher(testScheduler)
        )
        test(api)
    }
}
