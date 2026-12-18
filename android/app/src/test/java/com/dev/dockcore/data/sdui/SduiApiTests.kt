package com.dev.dockcore.data.sdui

import com.dev.dockcore.data.network.BASE_URL
import com.dev.dockcore.data.network.networkModule
import com.dev.dockcore.data.network.withClient
import com.dev.dockcore.data.results.assertFailure
import com.dev.dockcore.data.results.assertSuccess
import com.dev.dockcore.data.results.errors.InvalidResponseError
import com.dev.dockcore.data.results.errors.InvalidRouteError
import com.dev.dockcore.data.results.errors.NotConfiguredError
import com.dev.dockcore.sdui.models.SduiActionRequest
import com.dev.dockcore.sdui.models.SduiScreen
import com.dev.dockcore.sdui.nodes.ColumnNode
import com.dev.dockcore.sdui.nodes.UnknownNode
import com.dev.dockcore.sdui.serialization.SduiJson
import io.ktor.client.engine.mock.MockRequestHandler
import io.ktor.client.engine.mock.respond
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.Headers
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpMethod
import io.ktor.http.headersOf
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.Json
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test
import org.koin.core.KoinApplication
import org.koin.dsl.koinApplication

class SduiApiTests {
    @Test
    fun loadsGoldenScreenFromConfiguredBaseUrl() = runTest {
        val handler: MockRequestHandler = { request ->
            assertEquals(HttpMethod.Get, request.method)
            assertEquals("$BASE_URL/api/sdui/nodes", request.url.toString())
            respond(content = readContractFile(fileName = "nodes-screen.json"), headers = jsonHeaders)
        }
        withApi(handler = handler) { api ->
            val screen: SduiScreen = api.getScreen().assertSuccess()
            assertEquals("nodes", screen.screenId)
            assertTrue(screen.root is ColumnNode)
        }
    }

    @Test
    fun preservesUnknownNodesOnNestedRoutes() = runTest {
        val route: String = "/api/sdui/nodes/home-pc/modules/docker.compose/logs/api-gateway?limit=20"
        val handler: MockRequestHandler = { request ->
            assertEquals("$BASE_URL$route", request.url.toString())
            respond(content = readContractFile(fileName = "unknown-node-fallback.json"), headers = jsonHeaders)
        }
        withApi(handler = handler) { api ->
            val screen: SduiScreen = api.getScreen(route = route).assertSuccess()
            val root: ColumnNode = screen.root as ColumnNode
            assertTrue(root.children.any { it is UnknownNode && it.rawType == "line_chart" })
        }
    }

    @Test
    fun postsActionAndDecodesUpdatedScreen() = runTest {
        val expectedJson: String = readContractFile(fileName = "action-request.json")
        val action: SduiActionRequest = SduiJson.decodeActionRequest(json = expectedJson)
        val handler: MockRequestHandler = { request ->
            assertEquals(HttpMethod.Post, request.method)
            assertEquals("$BASE_URL/api/sdui/actions", request.url.toString())
            val actualJson: String = request.body.toByteArray().decodeToString()
            assertEquals(
                Json.parseToJsonElement(string = expectedJson),
                Json.parseToJsonElement(string = actualJson)
            )
            respond(content = readContractFile(fileName = "module-screen.json"), headers = jsonHeaders)
        }
        withApi(handler = handler) { api ->
            api.invokeAction(request = action).assertSuccess()
        }
    }

    @Test
    fun mapsMalformedJsonAndNonPrimitiveDiscriminator() = runTest {
        val invalidType: String = """{"screenId":"test","title":"Test","root":{"type":{}}}"""
        for (body: String in listOf("{", invalidType)) {
            withApi(handler = { respond(content = body, headers = jsonHeaders) }) { api ->
                assertEquals(InvalidResponseError(), api.getScreen().assertFailure())
            }
        }
    }

    @Test
    fun mapsUnsupportedResponseContentType() = runTest {
        val headers: Headers = headersOf(HttpHeaders.ContentType, "text/html")
        withApi(handler = { respond(content = "<html></html>", headers = headers) }) { api ->
            assertEquals(InvalidResponseError(), api.getScreen().assertFailure())
        }
    }

    @Test
    fun mapsMalformedContentTypeOnScreenAndActionResponses() = runTest {
        val headers: Headers = headersOf(HttpHeaders.ContentType, "json")
        val action: SduiActionRequest = SduiJson.decodeActionRequest(
            json = readContractFile(fileName = "action-request.json")
        )
        val screen: String = readContractFile(fileName = "nodes-screen.json")
        withApi(handler = { respond(content = screen, headers = headers) }) { api ->
            assertEquals(InvalidResponseError(), api.getScreen().assertFailure())
            assertEquals(InvalidResponseError(), api.invokeAction(request = action).assertFailure())
        }
    }

    @Test
    fun rejectsExternalAndTraversalRoutesBeforeSending() = runTest {
        withApi(handler = { error("Unexpected request") }) { api ->
            val routes: List<String> = listOf(
                "https://example.org", "//example.org", "/api/sdui/nodes/../actions",
                "/api/sdui/nodes/%2e%2e/actions", "/api/sdui/nodes/bad%zz",
                "/api/sdui/nodes/home-pc/modules/docker.compose/%20..%20/logs",
                "/api/sdui/nodes/home-pc/modules/docker.compose/%20%2e%20/logs",
                "/api/sdui/actions", "/api/sdui/nodes-other", "/api/sdui/nodes#details",
                "/api/sdui/nodes/home#details", "/api/sdui/nodes?limit=20#details",
                "/api/sdui/nodes/home%5Cpc", "/api/sdui/nodes/home%0Apc",
            )
            for (route: String in routes) {
                assertEquals(InvalidRouteError(), api.getScreen(route = route).assertFailure())
            }
        }
    }

    @Test
    fun resolvesSingletonApiAndFailsClosedWithoutBaseUrl() = runTest {
        val app: KoinApplication = koinApplication { modules(networkModule(apiBaseUrl = "")) }
        try {
            val api: SduiApi = app.koin.get()
            assertSame(api, app.koin.get<SduiApi>())
            assertEquals(NotConfiguredError(), api.getScreen().assertFailure())
        } finally {
            app.close()
        }
    }

    private val jsonHeaders: Headers = headersOf(HttpHeaders.ContentType, "application/json")

    private fun readContractFile(fileName: String): String =
        checkNotNull(javaClass.getResourceAsStream("/$fileName")) {
            "Missing golden fixture: $fileName"
        }.bufferedReader().use { it.readText() }

    private suspend fun TestScope.withApi(handler: MockRequestHandler, test: suspend (SduiApi) -> Unit) {
        withClient(handler = handler) { client ->
            test(SduiApi(client = client))
        }
    }
}
