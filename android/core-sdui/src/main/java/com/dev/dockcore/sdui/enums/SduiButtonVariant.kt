package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiButtonVariant {
    @SerialName("primary")
    Primary,

    @SerialName("secondary")
    Secondary,

    @SerialName("destructive")
    Destructive,
}
