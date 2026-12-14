package com.dev.dockcore.sdui.serialization

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.models.SduiActionRequest
import com.dev.dockcore.sdui.models.SduiScreen
import com.dev.dockcore.sdui.nodes.UiNode
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.json.Json
import kotlinx.serialization.modules.SerializersModule

object SduiJson {
    const val DISCRIMINATOR_PROPERTY: String = "type"

    @OptIn(ExperimentalSerializationApi::class)
    val Default: Json = Json {
        classDiscriminator = DISCRIMINATOR_PROPERTY
        ignoreUnknownKeys = true
        encodeDefaults = true
        explicitNulls = false
        isLenient = false
        serializersModule = SerializersModule {
            polymorphicDefaultDeserializer(baseClass = UiNode::class) { _: String? ->
                UnknownNodeSerializer
            }
            polymorphicDefaultDeserializer(baseClass = SduiAction::class) { _: String? ->
                UnknownActionSerializer
            }
        }
    }

    fun decodeScreen(json: String): SduiScreen =
        Default.decodeFromString(deserializer = SduiScreen.serializer(), string = json)

    fun encodeScreen(screen: SduiScreen): String =
        Default.encodeToString(serializer = SduiScreen.serializer(), value = screen)

    fun decodeActionRequest(json: String): SduiActionRequest =
        Default.decodeFromString(deserializer = SduiActionRequest.serializer(), string = json)

    fun encodeActionRequest(request: SduiActionRequest): String =
        Default.encodeToString(serializer = SduiActionRequest.serializer(), value = request)
}
