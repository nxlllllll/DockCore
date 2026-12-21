package com.dev.dockcore.sdui

import com.dev.dockcore.sdui.models.SduiVersion
import com.dev.dockcore.sdui.serialization.SduiJson
import kotlinx.serialization.SerializationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class SduiVersionTests {
    @Test
    fun parseAndFormat_shouldRoundTripFourComponents() {
        val version: SduiVersion = SduiVersion.parse(raw = "1.2.3.4")

        assertEquals(1, version.major)
        assertEquals(2, version.minor)
        assertEquals(3, version.build)
        assertEquals(4, version.revision)
        assertEquals("1.2.3.4", version.toString())
        assertEquals("0.1.0.0", SduiVersion.parse(raw = "0.1.0.0").toString())
    }

    @Test
    fun compareTo_shouldOrderByComponents() {
        val v1000: SduiVersion = SduiVersion(major = 1, minor = 0, build = 0, revision = 0)
        val v1001: SduiVersion = SduiVersion(major = 1, minor = 0, build = 0, revision = 1)
        val v1010: SduiVersion = SduiVersion(major = 1, minor = 0, build = 1, revision = 0)
        val v1100: SduiVersion = SduiVersion(major = 1, minor = 1, build = 0, revision = 0)
        val v2000: SduiVersion = SduiVersion(major = 2, minor = 0, build = 0, revision = 0)

        assertTrue(v1000 < v1001)
        assertTrue(v1001 < v1010)
        assertTrue(v1010 < v1100)
        assertTrue(v1100 < v2000)
        assertEquals(0, v1000.compareTo(other = SduiContract.VERSION))
    }

    @Test
    fun constructor_shouldRejectNegativeComponents() {
        val invalidBuilders: List<() -> SduiVersion> = listOf(
            { SduiVersion(major = -1, minor = 0, build = 0, revision = 0) },
            { SduiVersion(major = 1, minor = -1, build = 0, revision = 0) },
            { SduiVersion(major = 1, minor = 0, build = -1, revision = 0) },
            { SduiVersion(major = 1, minor = 0, build = 0, revision = -1) },
        )

        for (builder: () -> SduiVersion in invalidBuilders) {
            var thrown: IllegalArgumentException? = null
            try {
                val created: SduiVersion = builder()
                assertTrue("Expected failure, got $created.", false)
            } catch (ex: IllegalArgumentException) {
                thrown = ex
            }
            assertTrue("Expected IllegalArgumentException for negative version component.", thrown != null)
        }
    }

    @Test
    fun serializer_shouldRejectNonStringContractVersion() {
        val invalidJson: String = """
            {
              "contractVersion": 1,
              "screenId": "test",
              "title": "Test",
              "root": { "type": "divider" }
            }
        """.trimIndent()

        var thrown: SerializationException? = null
        try {
            SduiJson.decodeScreen(json = invalidJson)
        } catch (ex: SerializationException) {
            thrown = ex
        }
        assertTrue("Expected SerializationException for numeric contractVersion.", thrown != null)
    }

    @Test
    fun serializer_shouldRejectInvalidVersionStrings() {
        val invalidValues: List<String> = listOf(
            "",
            "1",
            "1.0",
            "1.0.0",
            "1.0.0.0.0",
            "1..0.0",
            "1.0.+1.0",
            "1.0.-1.0",
            "1.0.a.0",
            " 1.0.0.0",
            "1.0.0.0 ",
            "\u0661.\u0660.\u0660.\u0660",
            "2147483648.0.0.0",
        )

        for (raw: String in invalidValues) {
            val invalidJson: String = """
                {
                  "contractVersion": "$raw",
                  "screenId": "test",
                  "title": "Test",
                  "root": { "type": "divider" }
                }
            """.trimIndent()

            var thrown: SerializationException? = null
            try {
                SduiJson.decodeScreen(json = invalidJson)
            } catch (ex: SerializationException) {
                thrown = ex
            }
            assertTrue("Expected SerializationException for contractVersion '$raw'.", thrown != null)
        }
    }
}
