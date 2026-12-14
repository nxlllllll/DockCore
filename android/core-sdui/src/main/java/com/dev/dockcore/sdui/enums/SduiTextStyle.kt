package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiTextStyle {
    @SerialName("title")
    Title,

    @SerialName("subtitle")
    Subtitle,

    @SerialName("body")
    Body,

    @SerialName("label")
    Label,

    @SerialName("mono")
    Mono,

    @SerialName("caption")
    Caption,
}
