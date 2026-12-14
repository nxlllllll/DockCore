package com.dev.dockcore.sdui.models

import com.dev.dockcore.sdui.SduiContract
import com.dev.dockcore.sdui.nodes.ButtonNode
import com.dev.dockcore.sdui.nodes.UiNode
import kotlinx.serialization.Serializable

@Serializable
data class SduiScreen(
    val contractVersion: SduiVersion = SduiContract.VERSION,
    val screenId: String,
    val title: String,
    val subtitle: String? = null,
    val badge: SduiBadge? = null,
    val menu: List<SduiMenuItem>? = null,
    val root: UiNode,
    val bottomActions: List<ButtonNode>? = null,
)
