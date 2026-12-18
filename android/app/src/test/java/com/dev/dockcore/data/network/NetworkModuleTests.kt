package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.assertFailure
import com.dev.dockcore.data.results.errors.HttpError
import com.dev.dockcore.data.sdui.SduiApi
import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.respond
import io.ktor.client.plugins.HttpPlainText
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.plugins.pluginOrNull
import io.ktor.client.request.get
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.job
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.runTest
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import mockwebserver3.QueueDispatcher
import okhttp3.Headers.Companion.headersOf
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNotSame
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test
import org.koin.core.KoinApplication
import org.koin.core.module.Module
import org.koin.core.qualifier.qualifier
import org.koin.dsl.koinApplication
import org.koin.dsl.module
import org.koin.dsl.onClose

class NetworkModuleTests {
    @Test
    fun providesSeparateSingletonsAndClosesBothWithKoin() {
        val app: KoinApplication = koinApplication { modules(networkModule(apiBaseUrl = "")) }
        val api: HttpClient
        val assets: HttpClient
        try {
            api = app.koin.get(qualifier = qualifier<ControlPlaneApi>())
            assets = app.koin.get(qualifier = qualifier<RemoteAssets>())
            assertNotSame(api, assets)
            assertSame(api, app.koin.get<HttpClient>(qualifier = qualifier<ControlPlaneApi>()))
            assertSame(assets, app.koin.get<HttpClient>(qualifier = qualifier<RemoteAssets>()))
            assertNull(app.koin.getOrNull<HttpClient>())
            val client: IApiClient = app.koin.get()
            assertSame(client, app.koin.get<IApiClient>())
            assertNotNull(api.pluginOrNull(ContentNegotiation))
            assertNull(assets.pluginOrNull(ContentNegotiation))
            assertNull(api.pluginOrNull(HttpPlainText))
            assertNotNull(assets.pluginOrNull(HttpPlainText))
        } finally {
            app.close()
        }
        assertTrue(api.coroutineContext.job.isCompleted)
        assertTrue(assets.coroutineContext.job.isCompleted)
    }

    @Test
    fun routesScreenRequestsToControlPlaneClient() = runTest {
        val app: KoinApplication = koinApplication {
            modules(
                networkModule(apiBaseUrl = "https://example.org"),
                testNetworkOverrides()
            )
        }
        try {
            val api: SduiApi = app.koin.get()
            assertEquals(HttpError(statusCode = 503), api.getScreen().assertFailure())
        } finally {
            app.close()
        }
    }

    @Test
    fun bothClientsReturn408WithoutRetryOnOverflowingDelay() =
        assertOverflowHandled(status = HttpStatusCode.RequestTimeout)

    @Test
    fun bothClientsReturn503WithoutRetryOnOverflowingDelay() =
        assertOverflowHandled(status = HttpStatusCode.ServiceUnavailable)

    private fun assertOverflowHandled(status: HttpStatusCode) = runBlocking {
        MockWebServer().use { server ->
            server.dispatcher = QueueDispatcher().apply { setFailFast(failFast = true) }
            server.start()
            val baseUrl: String = server.url(path = "/").toString().trimEnd('/')
            val app: KoinApplication = koinApplication { modules(networkModule(apiBaseUrl = baseUrl)) }
            try {
                val api: SduiApi = app.koin.get()
                val assets: HttpClient = app.koin.get(qualifier = qualifier<RemoteAssets>())
                val response: MockResponse = MockResponse(
                    code = status.value,
                    headers = headersOf(HttpHeaders.RetryAfter, "2147483648")
                )

                server.enqueue(response = response)
                assertEquals(HttpError(statusCode = status.value), api.getScreen().assertFailure())
                assertEquals(1, server.requestCount)

                server.enqueue(response = response)
                assertEquals(status, assets.get(urlString = "$baseUrl/icon.svg").status)
                assertEquals(2, server.requestCount)
            } finally {
                app.close()
            }
        }
    }

    private fun testNetworkOverrides(): Module = module {
        single(qualifier = qualifier<ControlPlaneApi>()) {
            HttpClient(MockEngine) {
                engine {
                    addHandler { respond(content = "", status = HttpStatusCode.ServiceUnavailable) }
                }
            }
        }.onClose { it?.close() }

        single<HttpClient>(qualifier = qualifier<RemoteAssets>()) {
            error("SDUI must not resolve the assets client")
        }
    }
}
