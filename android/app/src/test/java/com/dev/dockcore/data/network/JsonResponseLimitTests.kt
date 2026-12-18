package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.AppResult
import com.dev.dockcore.data.results.assertFailure
import com.dev.dockcore.data.results.assertSuccess
import com.dev.dockcore.data.results.errors.InvalidResponseError
import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.respond
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.request.prepareGet
import io.ktor.client.statement.bodyAsChannel
import io.ktor.http.Headers
import io.ktor.http.HttpHeaders
import io.ktor.http.headersOf
import io.ktor.utils.io.discard
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class JsonResponseLimitTests {
    private val jsonHeaders: Headers = headersOf(HttpHeaders.ContentType, "application/json")

    @Test
    fun checksJsonBytesWithoutContentLength() = runTest {
        val json: String = "\"\u00e9\""
        val padding: String = " ".repeat(n = MAX_JSON_RESPONSE_BYTES.toInt() - json.encodeToByteArray().size)
        val atLimit: String = json + padding

        withClient(handler = { respond(content = atLimit, headers = jsonHeaders) }) { client ->
            assertEquals("\u00e9", client.get<String>(route = "/label").assertSuccess())
        }
        withClient(handler = { respond(content = "$atLimit ", headers = jsonHeaders) }) { client ->
            assertEquals(InvalidResponseError(), client.get<String>(route = "/label").assertFailure())
        }
    }

    @Test
    fun allowsRequestsLargerThanTheResponseLimit() = runTest {
        val payload: String = "x".repeat(n = MAX_JSON_RESPONSE_BYTES.toInt())
        withClient(handler = { request ->
            assertTrue(request.body.toByteArray().size > MAX_JSON_RESPONSE_BYTES)
            respond(content = "1", headers = jsonHeaders)
        }) { client ->
            val result: AppResult<Int> = client.post(route = "/message", body = payload)
            assertEquals(1, result.assertSuccess())
        }
    }

    @Test
    fun streamsFilesLargerThanTheJsonLimit() = runTest {
        val file: ByteArray = ByteArray(size = MAX_JSON_RESPONSE_BYTES.toInt() + 1)
        val headers: Headers = headersOf(HttpHeaders.ContentType, "application/octet-stream")
        HttpClient(MockEngine) {
            configureApiClient()
            engine { addHandler { respond(content = file, headers = headers) } }
        }.use { client ->
            client.prepareGet(urlString = "$BASE_URL/file").execute { response ->
                assertEquals(file.size.toLong(), response.bodyAsChannel().discard())
            }
        }
    }
}
