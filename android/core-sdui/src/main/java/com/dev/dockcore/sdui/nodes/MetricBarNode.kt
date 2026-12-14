package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.enums.SduiTone
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("metric_bar")
data class MetricBarNode(
    val label: String,
    val valueText: String,
    val percent: Int,
    val tone: SduiTone? = null,
) : UiNode
