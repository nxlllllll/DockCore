package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiMenuTone {
    @SerialName("neutral")
    Neutral,

    @SerialName("error")
    Error,
}
