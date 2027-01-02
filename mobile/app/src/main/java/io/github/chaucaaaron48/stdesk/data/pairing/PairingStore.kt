package io.github.chaucaaaron48.stdesk.data.pairing

/**
 * El PC con el que está emparejado el móvil.
 *
 * @property address "IP:puerto" con el que se conecta ("192.168.1.20:8765"). Se puede cambiar
 *   a mano si el PC cambia de IP: la huella y el token siguen protegiendo la conexión.
 * @property fingerprint huella del certificado del PC; solo se acepta ese certificado.
 * @property token lo que demuestra al PC que este móvil está emparejado.
 */
data class PairedServer(
    val address: String,
    val fingerprint: String,
    val token: String,
) {
    /** Sin el token en el texto: así no acaba en un log por accidente. */
    override fun toString() = "PairedServer(address=$address, fingerprint=$fingerprint)"
}

/** Puerto: guarda el emparejamiento con el PC (sustituye a la antigua dirección guardada). */
interface PairingStore {
    /** El PC emparejado, o null si el móvil todavía no se ha emparejado. */
    fun load(): PairedServer?

    fun save(server: PairedServer)

    fun clear()
}
