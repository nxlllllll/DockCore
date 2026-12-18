package com.dev.dockcore.data.network

import com.dev.dockcore.data.network.interceptors.RetryAfterInterceptor
import com.dev.dockcore.data.sdui.SduiApi
import com.dev.dockcore.sdui.serialization.SduiJson
import io.ktor.client.HttpClient
import io.ktor.client.HttpClientConfig
import io.ktor.client.engine.okhttp.OkHttp
import io.ktor.client.engine.okhttp.OkHttpConfig
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.http.ContentType
import io.ktor.serialization.kotlinx.KotlinxSerializationConverter
import kotlinx.coroutines.Dispatchers
import org.koin.core.module.Module
import org.koin.core.qualifier.qualifier
import org.koin.dsl.module
import org.koin.dsl.onClose

internal const val CONNECT_TIMEOUT_MILLIS: Long = 10_000
internal const val REQUEST_TIMEOUT_MILLIS: Long = 30_000
internal const val SOCKET_TIMEOUT_MILLIS: Long = 30_000
internal const val MAX_JSON_RESPONSE_BYTES: Long = 1024L * 1024

fun networkModule(apiBaseUrl: String): Module = module {
    single(qualifier = qualifier<ControlPlaneApi>()) {
        createOkHttpClient { configureApiClient() }
    }.onClose { it?.close() }

    single(qualifier = qualifier<RemoteAssets>()) {
        createOkHttpClient { configureTransport() }
    }.onClose { it?.close() }

    single<IApiClient> {
        KtorApiClient(
            client = get(qualifier = qualifier<ControlPlaneApi>()),
            apiBaseUrl = apiBaseUrl,
            decodingDispatcher = Dispatchers.Default
        )
    }

    single { SduiApi(client = get()) }
}

private fun createOkHttpClient(configure: HttpClientConfig<OkHttpConfig>.() -> Unit): HttpClient =
    HttpClient(OkHttp) {
        engine { addNetworkInterceptor(interceptor = RetryAfterInterceptor) }
        configure()
    }

internal fun HttpClientConfig<*>.configureApiClient() {
    configureTransport()
    useDefaultTransformers = false
    install(ContentNegotiation) {
        removeIgnoredType(String::class)
        register(
            contentType = ContentType.Application.Json,
            converter = LimitedJsonConverter(
                delegate = KotlinxSerializationConverter(format = SduiJson.Default),
                maxBytes = MAX_JSON_RESPONSE_BYTES
            )
        )
    }
}

private fun HttpClientConfig<*>.configureTransport() {
    followRedirects = false
    install(HttpTimeout) {
        connectTimeoutMillis = CONNECT_TIMEOUT_MILLIS
        requestTimeoutMillis = REQUEST_TIMEOUT_MILLIS
        socketTimeoutMillis = SOCKET_TIMEOUT_MILLIS
    }
}
