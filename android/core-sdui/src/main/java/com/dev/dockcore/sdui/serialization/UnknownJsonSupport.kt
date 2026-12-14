package com.dev.dockcore.sdui.serialization

import kotlinx.serialization.SerializationException
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.json.JsonDecoder
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive

internal object UnknownJsonSupport {
    fun decodeJsonObject(decoder: Decoder, ownerName: String): JsonObject {
        val jsonDecoder: JsonDecoder = (decoder as? JsonDecoder)
            ?: throw SerializationException(message = "$ownerName supports JSON decoding only.")

        val element: JsonElement = jsonDecoder.decodeJsonElement()
        return (element as? JsonObject)
            ?: throw SerializationException(message = "Expected JSON object in $ownerName.")
    }

    fun extractDiscriminator(jsonObject: JsonObject): String {
        val primitive: JsonPrimitive? = jsonObject[SduiJson.DISCRIMINATOR_PROPERTY] as? JsonPrimitive
        if (primitive != null && primitive.isString) {
            return primitive.content
        }
        return ""
    }
}
