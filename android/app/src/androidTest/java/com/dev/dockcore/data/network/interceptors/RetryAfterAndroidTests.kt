package com.dev.dockcore.data.network.interceptors

import com.dev.dockcore.data.network.RemoteAssets
import com.dev.dockcore.data.network.networkModule
import com.dev.dockcore.data.results.Failure
import com.dev.dockcore.data.results.errors.HttpError
import com.dev.dockcore.data.sdui.SduiApi
import io.ktor.client.HttpClient
import io.ktor.client.request.get
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.runBlocking
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import mockwebserver3.QueueDispatcher
import okhttp3.Headers
import org.junit.Assert.assertEquals
import org.junit.Test
import org.koin.core.KoinApplication
import org.koin.core.qualifier.qualifier
import org.koin.dsl.koinApplication

class RetryAfterAndroidTests {
    @Test
    fun preservesHttpErrorsForOverflowEndingInArabicIndicEight() =
        assertNoRetry(retryAfter = "214748364\u0668")

    @Test
    fun preservesHttpErrorsForSupplementaryDigit() =
        assertNoRetry(retryAfter = "\uD835\uDFD6")

    private fun assertNoRetry(retryAfter: String) = runBlocking {
        val headers: Headers = Headers.Builder()
            .addUnsafeNonAscii(name = HttpHeaders.RetryAfter, value = retryAfter)
            .build()

        MockWebServer().use { server ->
            server.dispatcher = QueueDispatcher().apply { setFailFast(failFast = true) }
            server.start()
            val baseUrl: String = server.url(path = "/").toString().trimEnd('/')
            val app: KoinApplication = koinApplication { modules(networkModule(apiBaseUrl = baseUrl)) }
            try {
                val api: SduiApi = app.koin.get()
                val assets: HttpClient = app.koin.get(qualifier = qualifier<RemoteAssets>())
                for (status in listOf(HttpStatusCode.RequestTimeout, HttpStatusCode.ServiceUnavailable)) {
                    val response: MockResponse = MockResponse(code = status.value, headers = headers)
                    val before: Int = server.requestCount

                    server.enqueue(response = response)
                    assertEquals(Failure(error = HttpError(statusCode = status.value)), api.getScreen())
                    assertEquals(before + 1, server.requestCount)

                    server.enqueue(response = response)
                    assertEquals(status, assets.get(urlString = "$baseUrl/icon.svg").status)
                    assertEquals(before + 2, server.requestCount)
                }
            } finally {
                app.close()
            }
        }
    }
}
