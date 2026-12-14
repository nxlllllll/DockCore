package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.enums.SduiButtonVariant
import com.dev.dockcore.sdui.models.SduiIcon
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("button")
data class ButtonNode(
    val label: String,
    val icon: SduiIcon? = null,
    val variant: SduiButtonVariant = SduiButtonVariant.Primary,
    val action: SduiAction,
) : UiNode
