package com.dev.dockcore.sdui.actions

import com.dev.dockcore.sdui.enums.SduiActionRisk
import com.dev.dockcore.sdui.models.SduiConfirmation
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

@Serializable
@SerialName("invoke")
data class InvokeAction(
    val nodeId: String,
    val moduleId: String,
    val command: String,
    val payload: JsonObject? = null,
    val risk: SduiActionRisk = SduiActionRisk.Safe,
    val confirmation: SduiConfirmation? = null,
) : SduiAction
