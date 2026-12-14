package com.dev.dockcore.sdui.models

import com.dev.dockcore.sdui.SduiContract
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

@Serializable
data class SduiActionRequest(
    val contractVersion: SduiVersion = SduiContract.VERSION,
    val nodeId: String,
    val moduleId: String,
    val command: String,
    val payload: JsonObject? = null,
    val confirmedInput: String? = null,
)
