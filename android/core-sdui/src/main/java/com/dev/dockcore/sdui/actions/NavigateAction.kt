package com.dev.dockcore.sdui.actions

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("navigate")
data class NavigateAction(val route: String) : SduiAction
