package com.dev.dockcore.sdui

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.actions.UnknownAction
import com.dev.dockcore.sdui.infrastructure.RepositoryPaths
import com.dev.dockcore.sdui.models.SduiActionRequest
import com.dev.dockcore.sdui.models.SduiScreen
import com.dev.dockcore.sdui.nodes.BadgeNode
import com.dev.dockcore.sdui.nodes.ButtonNode
import com.dev.dockcore.sdui.nodes.ColumnNode
import com.dev.dockcore.sdui.nodes.TextNode
import com.dev.dockcore.sdui.nodes.UiNode
import com.dev.dockcore.sdui.nodes.UnknownNode
import com.dev.dockcore.sdui.serialization.SduiJson
import java.io.File
import kotlin.reflect.KClass
import kotlin.reflect.full.findAnnotation
import kotlinx.serialization.SerialName
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class SduiContractTests {
    private val roundTripScreenFixtures: List<String> = listOf(
        "nodes-screen.json",
        "module-screen.json",
        "incident-screen.json",
    )

    @Test
    fun goldenScreenFixtures_shouldRoundTrip_withTypeDiscriminatorFirst() {
        for (fileName: String in roundTripScreenFixtures) {
            val rawJson: String = readContractFile(fileName = fileName)
            val screen: SduiScreen = SduiJson.decodeScreen(json = rawJson)
            val roundTrippedJson: String = SduiJson.encodeScreen(screen = screen)

            assertJsonEqual(expectedJson = rawJson, actualJson = roundTrippedJson, context = fileName)

            val rootElement: JsonElement = Json.parseToJsonElement(string = roundTrippedJson)
            for (obj: JsonObject in enumerateObjects(root = rootElement)) {
                val propertyNames: List<String> = obj.keys.toList()
                val discriminatorIndex: Int = propertyNames.indexOf(element = SduiJson.DISCRIMINATOR_PROPERTY)
                if (discriminatorIndex != -1) {
                    assertEquals(
                        "Discriminator must appear first in $fileName.",
                        0,
                        discriminatorIndex,
                    )
                }
            }
        }
    }

    @Test
    fun goldenActionRequestFixture_shouldRoundTrip() {
        val rawJson: String = readContractFile(fileName = "action-request.json")
        val request: SduiActionRequest = SduiJson.decodeActionRequest(json = rawJson)
        val roundTrippedJson: String = SduiJson.encodeActionRequest(request = request)

        assertJsonEqual(expectedJson = rawJson, actualJson = roundTrippedJson, context = "action-request.json")
    }

    @Test
    fun goldenUnknownNodeFallbackFixture_shouldDeserializeUnknownNodes_andRejectEncoding() {
        val rawJson: String = readContractFile(fileName = "unknown-node-fallback.json")
        val screen: SduiScreen = SduiJson.decodeScreen(json = rawJson)
        val root: ColumnNode = screen.root as ColumnNode

        assertEquals(4, root.children.size)
        assertTrue(root.children[0] is BadgeNode)

        val lineChart: UnknownNode = root.children[1] as UnknownNode
        assertEquals("line_chart", lineChart.rawType)
        assertEquals("Resource Telemetry · 1h", lineChart.rawJson?.get("title")?.jsonPrimitive?.content)

        val futureWidget: UnknownNode = root.children[2] as UnknownNode
        assertEquals("future_widget", futureWidget.rawType)

        assertTrue(root.children[3] is TextNode)

        var thrown: SerializationException? = null
        try {
            val encoded: String = SduiJson.encodeScreen(screen = screen)
            assertTrue("Expected SerializationException, got $encoded.", false)
        } catch (ex: SerializationException) {
            thrown = ex
        }
        assertTrue("Expected SerializationException when encoding UnknownNode.", thrown != null)
    }

    @Test
    fun roundTripScreenFixtures_shouldCoverAllRegisteredNodeAndActionTypes() {
        val observedTypes: MutableSet<String> = mutableSetOf()
        for (fileName: String in roundTripScreenFixtures) {
            val rawJson: String = readContractFile(fileName = fileName)
            val screen: SduiScreen = SduiJson.decodeScreen(json = rawJson)
            val roundTrippedJson: String = SduiJson.encodeScreen(screen = screen)
            val rootElement: JsonElement = Json.parseToJsonElement(string = roundTrippedJson)

            for (obj: JsonObject in enumerateObjects(root = rootElement)) {
                val typeElement: JsonPrimitive? = obj[SduiJson.DISCRIMINATOR_PROPERTY] as? JsonPrimitive
                if (typeElement != null && typeElement.isString) {
                    observedTypes.add(element = typeElement.content)
                }
            }
        }

        val registeredNodeDiscriminators: List<String> = extractRegisteredDiscriminators(
            sealedBase = UiNode::class,
            excludedSubtype = UnknownNode::class,
        )
        val registeredActionDiscriminators: List<String> = extractRegisteredDiscriminators(
            sealedBase = SduiAction::class,
            excludedSubtype = UnknownAction::class,
        )
        val allRegisteredDiscriminators: List<String> =
            registeredNodeDiscriminators + registeredActionDiscriminators

        for (discriminator: String in allRegisteredDiscriminators) {
            assertTrue(
                "Discriminator '$discriminator' must be covered by round-tripped screen fixtures.",
                observedTypes.contains(element = discriminator),
            )
        }
    }

    @Test
    fun unknownActionAndExtraUnknownFields_shouldDeserializeGracefully_andRejectEncoding() {
        val rawJson: String = """
            {
              "contractVersion": "1.0.0.0",
              "screenId": "compat.action-test",
              "title": "Action Compat",
              "extraFutureScreenField": "ignored",
              "root": {
                "type": "column",
                "children": [
                  {
                    "type": "button",
                    "label": "Future Action",
                    "extraButtonFlag": true,
                    "action": {
                      "type": "open_terminal_session",
                      "sessionId": "abc-123"
                    }
                  }
                ]
              }
            }
        """.trimIndent()

        val screen: SduiScreen = SduiJson.decodeScreen(json = rawJson)
        val root: ColumnNode = screen.root as ColumnNode
        val button: ButtonNode = root.children.single() as ButtonNode
        val action: UnknownAction = button.action as UnknownAction

        assertEquals("open_terminal_session", action.rawType)
        assertEquals("abc-123", action.rawJson?.get("sessionId")?.jsonPrimitive?.content)

        var thrown: SerializationException? = null
        try {
            val encoded: String = SduiJson.encodeScreen(screen = screen)
            assertTrue("Expected SerializationException, got $encoded.", false)
        } catch (ex: SerializationException) {
            thrown = ex
        }
        assertTrue("Expected SerializationException when encoding UnknownAction.", thrown != null)
    }

    private fun readContractFile(fileName: String): String {
        val file: File = File(RepositoryPaths.contractsV1Directory, fileName)
        assertTrue("Missing golden fixture: ${file.absolutePath}", file.isFile)
        return file.readText(charset = Charsets.UTF_8)
    }

    private fun assertJsonEqual(expectedJson: String, actualJson: String, context: String) {
        assertNoDuplicateKeys(rawJson = actualJson, context = context)
        val expectedElement: JsonElement = Json.parseToJsonElement(string = expectedJson)
        val actualElement: JsonElement = Json.parseToJsonElement(string = actualJson)
        assertEquals("JSON round-trip mismatch for $context.", expectedElement, actualElement)
    }

    private fun assertNoDuplicateKeys(rawJson: String, context: String) {
        val tokenRegex: Regex = Regex(pattern = """"((?:\\.|[^"\\])*)"|([{}:\[\],])""")
        val scopes: ArrayDeque<MutableSet<String>?> = ArrayDeque()
        var lastString: String? = null

        for (match: MatchResult in tokenRegex.findAll(input = rawJson)) {
            val stringToken: String? = match.groups[1]?.value
            if (stringToken != null) {
                lastString = stringToken
                continue
            }
            when (match.groups[2]?.value) {
                "{" -> scopes.addLast(element = mutableSetOf())
                "[" -> scopes.addLast(element = null)
                "}", "]" -> scopes.removeLast()
                ":" -> {
                    val key: String = requireNotNull(value = lastString)
                    val objectKeys: MutableSet<String> = requireNotNull(value = scopes.last())
                    assertTrue("Duplicate JSON key '$key' emitted in $context.", objectKeys.add(element = key))
                }
            }
        }
    }

    private fun extractRegisteredDiscriminators(
        sealedBase: KClass<*>,
        excludedSubtype: KClass<*>,
    ): List<String> {
        val discriminators: MutableList<String> = mutableListOf()
        for (subtype: KClass<*> in sealedBase.sealedSubclasses) {
            if (subtype == excludedSubtype) {
                continue
            }
            val annotation: SerialName = subtype.findAnnotation<SerialName>()
                ?: error(message = "Concrete SDUI subtype '${subtype.qualifiedName}' must declare @SerialName.")
            discriminators.add(element = annotation.value)
        }
        return discriminators
    }

    private fun enumerateObjects(root: JsonElement): List<JsonObject> {
        val collected: MutableList<JsonObject> = mutableListOf()
        val pending: ArrayDeque<JsonElement> = ArrayDeque()
        pending.addLast(element = root)

        while (pending.isNotEmpty()) {
            when (val current: JsonElement = pending.removeLast()) {
                is JsonObject -> {
                    collected.add(element = current)
                    for (value: JsonElement in current.values) {
                        pending.addLast(element = value)
                    }
                }

                is JsonArray -> {
                    for (item: JsonElement in current) {
                        pending.addLast(element = item)
                    }
                }

                else -> Unit
            }
        }

        return collected
    }
}
