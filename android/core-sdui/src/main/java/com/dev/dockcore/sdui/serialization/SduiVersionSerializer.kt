package com.dev.dockcore.sdui.serialization

import com.dev.dockcore.sdui.models.SduiVersion
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.descriptors.SerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import kotlinx.serialization.json.JsonDecoder
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonPrimitive

object SduiVersionSerializer : KSerializer<SduiVersion> {
    override val descriptor: SerialDescriptor = PrimitiveSerialDescriptor(
        serialName = "com.dev.dockcore.sdui.models.SduiVersion",
        kind = PrimitiveKind.STRING,
    )

    override fun deserialize(decoder: Decoder): SduiVersion {
        val raw: String = if (decoder is JsonDecoder) {
            val element: JsonElement = decoder.decodeJsonElement()
            val primitive: JsonPrimitive? = element as? JsonPrimitive
            if (primitive == null || !primitive.isString) {
                throw SerializationException("Contract version must be a JSON string.")
            }
            primitive.content
        } else {
            decoder.decodeString()
        }

        return try {
            SduiVersion.parse(raw = raw)
        } catch (ex: IllegalArgumentException) {
            throw SerializationException(ex.message ?: "Invalid contract version '$raw'.", ex)
        }
    }

    override fun serialize(encoder: Encoder, value: SduiVersion) =
        encoder.encodeString(value = value.toString())
}
