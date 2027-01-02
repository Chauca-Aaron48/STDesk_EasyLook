package io.github.chaucaaaron48.stdesk.data.pairing

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import androidx.core.content.edit
import dagger.hilt.android.qualifiers.ApplicationContext
import java.security.GeneralSecurityException
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec
import javax.inject.Inject
import javax.inject.Singleton

/**
 * Adaptador: guarda el emparejamiento en SharedPreferences, con el token cifrado por una clave
 * del Android Keystore.
 *
 * La clave vive en el hardware seguro del móvil y no se puede sacar de él: aunque alguien copie
 * el archivo de preferencias (o una copia de seguridad), no puede leer el token. Por lo mismo,
 * al restaurar la app en otro móvil el token no se puede descifrar y hay que emparejar de nuevo
 * (además, el archivo está excluido de las copias: ver res/xml/backup_rules.xml).
 *
 * Se guarda en memoria tras la primera lectura: el token se pide en cada petición al PC
 * (carátulas incluidas) y descifrarlo cada vez sería un gasto inútil.
 */
@Singleton
class KeystorePairingStore @Inject constructor(
    @ApplicationContext context: Context,
) : PairingStore {

    private val preferences = context.getSharedPreferences(FILE_NAME, Context.MODE_PRIVATE)

    @Volatile
    private var cached: PairedServer? = null

    @Volatile
    private var isLoaded = false

    @Synchronized
    override fun load(): PairedServer? {
        if (!isLoaded) {
            cached = readFromDisk()
            isLoaded = true
        }
        return cached
    }

    @Synchronized
    override fun save(server: PairedServer) {
        val (iv, encrypted) = encrypt(server.token)
        preferences.edit {
            putString(KEY_ADDRESS, server.address)
            putString(KEY_FINGERPRINT, server.fingerprint)
            putString(KEY_TOKEN_IV, iv)
            putString(KEY_TOKEN, encrypted)
        }
        cached = server
        isLoaded = true
    }

    @Synchronized
    override fun clear() {
        preferences.edit { clear() }
        cached = null
        isLoaded = true
    }

    private fun readFromDisk(): PairedServer? {
        val address = preferences.getString(KEY_ADDRESS, null) ?: return null
        val fingerprint = preferences.getString(KEY_FINGERPRINT, null) ?: return null
        val iv = preferences.getString(KEY_TOKEN_IV, null) ?: return null
        val encrypted = preferences.getString(KEY_TOKEN, null) ?: return null

        val token = try {
            decrypt(iv, encrypted)
        } catch (_: GeneralSecurityException) {
            // La clave ya no existe (app restaurada en otro móvil, datos borrados): hay que
            // emparejar otra vez.
            return null
        } catch (_: IllegalArgumentException) {
            return null
        }
        return PairedServer(address, fingerprint, token)
    }

    private fun encrypt(plain: String): Pair<String, String> {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.ENCRYPT_MODE, secretKey())
        return encode(cipher.iv) to encode(cipher.doFinal(plain.toByteArray(Charsets.UTF_8)))
    }

    private fun decrypt(iv: String, encrypted: String): String {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.DECRYPT_MODE, secretKey(), GCMParameterSpec(GCM_TAG_BITS, decode(iv)))
        return String(cipher.doFinal(decode(encrypted)), Charsets.UTF_8)
    }

    /** La clave AES del Keystore; se crea la primera vez. */
    private fun secretKey(): SecretKey {
        val keyStore = KeyStore.getInstance(ANDROID_KEYSTORE).apply { load(null) }
        (keyStore.getKey(KEY_ALIAS, null) as? SecretKey)?.let { return it }

        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, ANDROID_KEYSTORE)
        generator.init(
            KeyGenParameterSpec.Builder(KEY_ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build(),
        )
        return generator.generateKey()
    }

    private fun encode(bytes: ByteArray) = Base64.encodeToString(bytes, Base64.NO_WRAP)

    private fun decode(text: String): ByteArray = Base64.decode(text, Base64.NO_WRAP)

    private companion object {
        const val FILE_NAME = "stdesk_pairing"
        const val KEY_ADDRESS = "address"
        const val KEY_FINGERPRINT = "fingerprint"
        const val KEY_TOKEN_IV = "tokenIv"
        const val KEY_TOKEN = "token"

        const val ANDROID_KEYSTORE = "AndroidKeyStore"
        const val KEY_ALIAS = "stdesk_pairing_token"
        const val TRANSFORMATION = "AES/GCM/NoPadding"
        const val GCM_TAG_BITS = 128
    }
}
