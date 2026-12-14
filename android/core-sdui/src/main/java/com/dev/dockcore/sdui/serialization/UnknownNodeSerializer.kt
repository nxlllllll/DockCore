package com.dev.dockcore.sdui.serialization

import com.dev.dockcore.sdui.nodes.UnknownNode
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException
import kotlinx.serialization.descriptors.SerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import kotlinx.serialization.json.JsonObject

object UnknownNodeSerializer : KSerializer<UnknownNode> {
    override val descriptor: SerialDescriptor = JsonObject.serializer().descriptor

    override fun deserialize(decoder: Decoder): UnknownNode {
        val jsonObject: JsonObject = UnknownJsonSupport.decodeJsonObject(
            decoder = decoder,
            ownerName = "UnknownNodeSerializer",
        )
        val rawType: String = UnknownJsonSupport.extractDiscriminator(jsonObject = jsonObject)
        return UnknownNode(rawType = rawType, rawJson = jsonObject)
    }

    override fun serialize(encoder: Encoder, value: UnknownNode) =throw SerializationException(
        message = "UnknownNode is a decode-only fallback and cannot be serialized (rawType='${value.rawType}').",
    )
}
