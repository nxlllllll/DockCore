package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.AppResult
import com.dev.dockcore.data.results.assertFailure
import com.dev.dockcore.data.results.assertSuccess
import com.dev.dockcore.data.results.errors.HttpError
import com.dev.dockcore.data.results.errors.InvalidResponseError
import com.dev.dockcore.data.results.errors.NetworkError
import com.dev.dockcore.data.results.errors.TimeoutError
import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.MockRequestHandler
import io.ktor.client.engine.mock.respond
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.network.sockets.ConnectTimeoutException
import io.ktor.client.plugins.HttpRequestTimeoutException
import io.ktor.client.plugins.HttpTimeoutCapability
import io.ktor.client.plugins.HttpTimeoutConfig
import io.ktor.client.plugins.api.createClientPlugin
import io.ktor.http.Headers
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.headersOf
import io.ktor.utils.io.ByteChannel
import io.ktor.utils.io.ByteReadChannel
import java.io.IOException
import java.io.InterruptedIOException
import java.net.SocketTimeoutException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Test

class KtorApiClientTests {
    private val jsonHeaders: Headers = headersOf(HttpHeaders.ContentType, "application/json")

    @Test
    fun decodesJsonNumbersAndBooleansWithWhitespace() = runTest {
        withClient(handler = { respond(content = " 42\n", headers = jsonHeaders) }) { client ->
            assertEquals(42, client.get<Int>(route = "/count").assertSuccess())
        }
        withClient(handler = { respond(content = " 2.5 ", headers = jsonHeaders) }) { client ->
            assertEquals(2.5, client.get<Double>(route = "/ratio").assertSuccess(), 0.0)
        }
        withClient(handler = { respond(content = " true ", headers = jsonHeaders) }) { client ->
            assertEquals(true, client.get<Boolean>(route = "/enabled").assertSuccess())
        }
    }

    @Test
    fun encodesAndDecodesEscapedJsonStrings() = runTest {
        val handler: MockRequestHandler = { request ->
            assertEquals("\"say \\\"hi\\\"\"", request.body.toByteArray().decodeToString())
            respond(content = "\"first\\nsecond\"", headers = jsonHeaders)
        }
        withClient(handler = handler) { client ->
            val result: AppResult<String> = client.post(route = "/message", body = "say \"hi\"")
            assertEquals("first\nsecond", result.assertSuccess())
        }
    }

    @Test
    fun rejectsInvalidJsonPrimitives() = runTest {
        withClient(handler = { respond(content = "{}", headers = jsonHeaders) }) { client ->
            assertEquals(InvalidResponseError(), client.get<Int>(route = "/count").assertFailure())
        }
        withClient(handler = { respond(content = "yes", headers = jsonHeaders) }) { client ->
            assertEquals(InvalidResponseError(), client.get<Boolean>(route = "/enabled").assertFailure())
        }
        withClient(handler = { respond(content = "unquoted", headers = jsonHeaders) }) { client ->
            assertEquals(InvalidResponseError(), client.get<String>(route = "/message").assertFailure())
        }
    }

    @Test
    fun rejectsIntegerWithUnsupportedOrMalformedContentType() = runTest {
        for (contentType: String in listOf("text/html", "json")) {
            val headers: Headers = headersOf(HttpHeaders.ContentType, contentType)
            withClient(handler = { respond(content = "42", headers = headers) }) { client ->
                assertEquals(InvalidResponseError(), client.get<Int>(route = "/count").assertFailure())
            }
        }
    }

    @Test
    fun preservesGenericArgumentsForBothRequestAndResponse() = runTest {
        val handler: MockRequestHandler = { request ->
            assertEquals("[1,2]", request.body.toByteArray().decodeToString())
            respond(content = """["one","two"]""", headers = jsonHeaders)
        }
        withClient(handler = handler) { client ->
            val result: AppResult<List<String>> = client.post(route = "/labels", body = listOf(1, 2))
            assertEquals(listOf("one", "two"), result.assertSuccess())
        }
    }

    @Test
    fun mapsServerErrorsBeforeDecoding() = runTest {
        withClient(handler = { respond(content = "error", status = HttpStatusCode.InternalServerError) }) { client ->
            assertEquals(HttpError(statusCode = 500), client.get<Int>(route = "/value").assertFailure())
        }
    }

    @Test
    fun returnsHttpErrorWithoutWaitingForResponseBody() = runTest {
        val handler: MockRequestHandler = {
            val body: ByteReadChannel = object : ByteReadChannel by ByteChannel() {
                override suspend fun awaitContent(min: Int): Boolean =
                    error("Unexpected wait for the error response body")
            }
            respond(content = body, status = HttpStatusCode.InternalServerError)
        }
        withClient(handler = handler) { client ->
            assertEquals(HttpError(statusCode = 500), client.get<Int>(route = "/value").assertFailure())
            val result: AppResult<Int> = client.post(route = "/value", body = 1)
            assertEquals(HttpError(statusCode = 500), result.assertFailure())
        }
    }

    @Test
    fun mapsResponseBodyTimeoutToTimeoutError() = runTest {
        withClient(handler = failedResponseBody(cause = SocketTimeoutException())) { client ->
            assertEquals(TimeoutError(), client.get<Int>(route = "/value").assertFailure())
        }
    }

    @Test
    fun mapsResponseBodyIoFailureToNetworkError() = runTest {
        withClient(handler = failedResponseBody(cause = IOException())) { client ->
            assertEquals(NetworkError(), client.get<Int>(route = "/value").assertFailure())
        }
    }

    @Test(expected = CancellationException::class)
    fun propagatesResponseBodyCancellation() = runTest {
        withClient(handler = failedResponseBody(cause = CancellationException("Left screen"))) { client ->
            client.get<Int>(route = "/value")
        }
    }

    private fun failedResponseBody(cause: Throwable): MockRequestHandler = {
        val body: ByteChannel = ByteChannel()
        body.cancel(cause = cause)
        respond(content = body, headers = jsonHeaders)
    }

    @Test
    fun appliesTransportTimeoutsToRequests() = runTest {
        val handler: MockRequestHandler = { request ->
            val timeouts: HttpTimeoutConfig = checkNotNull(request.getCapabilityOrNull(HttpTimeoutCapability))
            assertEquals(CONNECT_TIMEOUT_MILLIS, timeouts.connectTimeoutMillis)
            assertEquals(REQUEST_TIMEOUT_MILLIS, timeouts.requestTimeoutMillis)
            assertEquals(SOCKET_TIMEOUT_MILLIS, timeouts.socketTimeoutMillis)
            respond(content = "1", headers = jsonHeaders)
        }
        withClient(handler = handler) { client -> client.get<Int>(route = "/value").assertSuccess() }
    }

    @Test
    fun returnsRedirectWithoutFollowingExternalLocation() = runTest {
        var requests: Int = 0
        val handler: MockRequestHandler = { request ->
            requests++
            assertEquals("$BASE_URL/value", request.url.toString())
            respond(
                content = "",
                status = HttpStatusCode.Found,
                headers = headersOf(HttpHeaders.Location, "https://external.example.org/screen")
            )
        }
        withClient(handler = handler) { client ->
            assertEquals(HttpError(statusCode = 302), client.get<Int>(route = "/value").assertFailure())
            assertEquals(1, requests)
        }
    }

    @Test
    fun mapsConnectionTimeoutToTimeoutError() = runTest {
        val handler: MockRequestHandler = {
            throw ConnectTimeoutException(message = "Connection timed out", cause = null)
        }
        withClient(handler = handler) { client ->
            assertEquals(TimeoutError(), client.get<Int>(route = "/value").assertFailure())
        }
    }

    @Test
    fun distinguishesTimeoutFromNetworkFailure() = runTest {
        withClient(handler = { throw HttpRequestTimeoutException(request = it) }) { client ->
            assertEquals(TimeoutError(), client.get<Int>(route = "/value").assertFailure())
        }
        withClient(handler = { throw SocketTimeoutException() }) { client ->
            assertEquals(TimeoutError(), client.get<Int>(route = "/value").assertFailure())
        }
        withClient(handler = { throw IOException() }) { client ->
            assertEquals(NetworkError(), client.get<Int>(route = "/value").assertFailure())
        }
        withClient(handler = { throw InterruptedIOException() }) { client ->
            assertEquals(NetworkError(), client.get<Int>(route = "/value").assertFailure())
        }
    }

    @Test(expected = CancellationException::class)
    fun propagatesCancellation() = runTest {
        withClient(handler = { throw CancellationException("Left screen") }) { client ->
            client.get<Int>(route = "/value")
        }
    }

    @Test
    fun propagatesUnexpectedDecoderFailuresAndCancellation() = runTest {
        val exceptions: List<Exception> = listOf(
            IllegalStateException("Decoder failed"),
            IllegalArgumentException("Invalid decoder argument"),
            CancellationException("Left")
        )
        for (exception: Exception in exceptions) {
            val failingDecoder = createClientPlugin("FailingDecoder") {
                transformResponseBody { _, _, _ -> throw exception }
            }
            HttpClient(MockEngine) {
                install(failingDecoder)
                engine { addHandler { respond(content = "[]") } }
            }.use { client ->
                val api: IApiClient = KtorApiClient(
                    client = client,
                    apiBaseUrl = BASE_URL,
                    decodingDispatcher = StandardTestDispatcher(testScheduler)
                )
                val thrown: Exception? = try {
                    api.get<List<String>>(route = "/labels")
                    null
                } catch (caught: Exception) {
                    caught
                }
                assertEquals(exception.javaClass, thrown?.javaClass)
                assertEquals(exception.message, thrown?.message)
            }
        }
    }
}
