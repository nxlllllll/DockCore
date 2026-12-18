package com.dev.dockcore.data.network.interceptors

import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import org.junit.Assert.assertEquals
import org.junit.Test

class RetryAfterInterceptorTests {
    private val client: OkHttpClient = OkHttpClient.Builder()
        .addNetworkInterceptor(interceptor = RetryAfterInterceptor)
        .build()

    @Test
    fun capsOnlyOverflowingDelaysOn408And503() {
        val maximum: String = Int.MAX_VALUE.toString()
        assertDelay(status = HttpStatusCode.RequestTimeout, value = "2147483648", expected = maximum)
        assertDelay(status = HttpStatusCode.ServiceUnavailable, value = "9".repeat(40), expected = maximum)
        assertDelay(status = HttpStatusCode.TooManyRequests, value = "2147483648")
    }

    @Test
    fun preservesValidDelaysDatesAndMalformedValues() {
        assertDelay(status = HttpStatusCode.RequestTimeout, value = "000000000060")
        assertDelay(status = HttpStatusCode.ServiceUnavailable, value = Int.MAX_VALUE.toString())
        assertDelay(status = HttpStatusCode.ServiceUnavailable, value = "Wed, 21 Oct 2015 07:28:00 GMT")
        assertDelay(status = HttpStatusCode.RequestTimeout, value = "2147483648s")
    }

    @Test
    fun preservesNegativeDelayWithoutRetry() {
        assertDelay(status = HttpStatusCode.RequestTimeout, value = "-1")
        assertDelay(status = HttpStatusCode.ServiceUnavailable, value = "-1")
    }

    @Test
    fun preservesRetryBehaviorWhenHeaderIsAbsent() {
        assertDelay(status = HttpStatusCode.ServiceUnavailable, value = null)
        assertRetried(status = HttpStatusCode.RequestTimeout, value = null)
    }

    @Test
    fun preservesImmediateRetriesForZeroDelay() {
        assertRetried(status = HttpStatusCode.RequestTimeout, value = "0")
        assertRetried(status = HttpStatusCode.ServiceUnavailable, value = "0")
    }

    private fun assertDelay(status: HttpStatusCode, value: String?, expected: String? = value) {
        withResponse(status = status, value = value, expectedRequests = 1) { response ->
            assertEquals(status.value, response.code)
            assertEquals(expected, response.header(name = HttpHeaders.RetryAfter))
            assertEquals("request-42", response.header(name = HttpHeaders.XRequestId))
            assertEquals("original", response.body.string())
        }
    }

    private fun assertRetried(status: HttpStatusCode, value: String?) {
        withResponse(status = status, value = value, expectedRequests = 2) { response ->
            assertEquals(HttpStatusCode.OK.value, response.code)
            assertEquals(status.value, response.priorResponse?.code)
        }
    }

    private fun withResponse(
        status: HttpStatusCode,
        value: String?,
        expectedRequests: Int,
        check: (Response) -> Unit
    ) {
        MockWebServer().use { server ->
            server.start()
            val first: MockResponse.Builder = MockResponse.Builder()
                .code(code = status.value)
                .addHeader(name = HttpHeaders.XRequestId, value = "request-42")
                .body(body = "original")
            if (value != null)
                first.addHeader(name = HttpHeaders.RetryAfter, value = value)

            server.enqueue(response = first.build())
            server.enqueue(response = MockResponse())
            val request: Request = Request.Builder().url(url = server.url(path = "/")).build()
            client.newCall(request = request).execute().use(check)
            assertEquals(expectedRequests, server.requestCount)
        }
    }
}
