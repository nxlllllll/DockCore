package com.dev.dockcore.sdui.actions

import com.dev.dockcore.sdui.serialization.UnknownActionSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

@Serializable(with = UnknownActionSerializer::class)
data class UnknownAction(
    val rawType: String,
    val rawJson: JsonObject? = null,
) : SduiAction
