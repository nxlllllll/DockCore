package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.enums.SduiStatusDot
import com.dev.dockcore.sdui.enums.SduiTone
import com.dev.dockcore.sdui.models.SduiBadge
import com.dev.dockcore.sdui.models.SduiIcon
import com.dev.dockcore.sdui.models.SduiMenuItem
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("card")
data class CardNode(
    val title: String,
    val subtitle: String? = null,
    val icon: SduiIcon? = null,
    val statusDot: SduiStatusDot? = null,
    val badge: SduiBadge? = null,
    val tone: SduiTone? = null,
    val action: SduiAction? = null,
    val menu: List<SduiMenuItem>? = null,
    val chips: List<String>? = null,
    val children: List<UiNode> = emptyList(),
) : UiNode
