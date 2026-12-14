package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.serialization.UnknownNodeSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

@Serializable(with = UnknownNodeSerializer::class)
data class UnknownNode(
    val rawType: String,
    val rawJson: JsonObject? = null,
) : UiNode
