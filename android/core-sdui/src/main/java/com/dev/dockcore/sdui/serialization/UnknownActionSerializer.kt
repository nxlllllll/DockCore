package com.dev.dockcore.sdui.serialization

import com.dev.dockcore.sdui.actions.UnknownAction
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException
import kotlinx.serialization.descriptors.SerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import kotlinx.serialization.json.JsonObject

object UnknownActionSerializer : KSerializer<UnknownAction> {
    override val descriptor: SerialDescriptor = JsonObject.serializer().descriptor

    override fun deserialize(decoder: Decoder): UnknownAction {
        val jsonObject: JsonObject = UnknownJsonSupport.decodeJsonObject(
            decoder = decoder,
            ownerName = "UnknownActionSerializer",
        )
        val rawType: String = UnknownJsonSupport.extractDiscriminator(jsonObject = jsonObject)
        return UnknownAction(rawType = rawType, rawJson = jsonObject)
    }

    override fun serialize(encoder: Encoder, value: UnknownAction) = throw SerializationException(
        message = "UnknownAction is a decode-only fallback and cannot be serialized (rawType='${value.rawType}').",
    )
}
