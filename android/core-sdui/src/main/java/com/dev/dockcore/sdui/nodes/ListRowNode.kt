package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.enums.SduiStatusDot
import com.dev.dockcore.sdui.models.SduiMenuItem
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("list_row")
data class ListRowNode(
    val title: String,
    val subtitle: String? = null,
    val statusDot: SduiStatusDot? = null,
    val statusLabel: String? = null,
    val trailingText: String? = null,
    val action: SduiAction? = null,
    val menu: List<SduiMenuItem>? = null,
) : UiNode
