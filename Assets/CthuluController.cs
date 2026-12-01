using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(Damageable))]
[RequireComponent(typeof(SpriteRenderer))]
public class CthulhuController : MonoBehaviour
{
    [Serializable]
    public class Plataforma
    {
        [Tooltip("Posición de la RAÍZ del boss de pie en el extremo izquierdo")]
        public Transform limiteIzquierdo;
        [Tooltip("Posición de la RAÍZ del boss de pie en el extremo derecho")]
        public Transform limiteDerecho;
    }

    [Header("Referencias")]
    [SerializeField] private DetectionZone zonaArena;
    [SerializeField] private Collider2D colliderCuerpo;
    [SerializeField] private GameObject barraJefe; // Opcional
    [SerializeField] private Plataforma[] plataformas;
    [SerializeField] private bool spriteMiraIzquierda = true;

    [Header("Hitboxes")]
    [SerializeField] private Collider2D hitbox1;
    [SerializeField] private Collider2D hitbox2;

    [Header("Destello")]
    [SerializeField] private Material materialDestello;
    [SerializeField] private float duracionDestello = 0.5f;

    [Header("Vuelo")]
    [SerializeField] private float velocidadVuelo = 25f;
    [SerializeField] private float alturaVuelo = 1.8f;
    [SerializeField] private float pausaEnAire = 0.08f;
    [SerializeField] private float tiempoMaximoSeguimiento = 1f;
    [SerializeField] private float multiplicadorDescenso = 1.2f;

    [Header("Velocidad de las animaciones de ataque")]
    [SerializeField] private float velocidadAtaque = 1.4f;

    [Header("Attack 1 - Zarpazo")]
    [SerializeField] private float distanciaAtaque1 = 4f;
    [SerializeField] private float avisoAtaque1 = 0.25f;

    [Header("Attack 2 - Estocada")]
    [SerializeField] private float distanciaAtaque2 = 6f;
    [SerializeField] private float avisoAtaque2 = 0.3f;

    [Header("Ritmo")]
    [SerializeField] private float tiempoVulnerable = 1.2f;
    [SerializeField, Range(0f, 1f)] private float umbralFase2 = 0.5f;
    [SerializeField] private float vulnerableFase2 = 0.9f;
    [SerializeField] private float multiplicadorAvisoFase2 = 0.85f;
    [SerializeField] private float pausaCombo = 0.15f;
    [Tooltip("Margen sobre la distancia de ataque antes de volver a volar en el combo")]
    [SerializeField] private float margenCombo = 3f;

    [Header("Reinicio")]
    [SerializeField] private float esperaReinicio = 1.5f;

    private static readonly int EstadoAtaque1 = Animator.StringToHash("attack1Boss");
    private static readonly int EstadoAtaque2 = Animator.StringToHash("attack2Boss");

    private Rigidbody2D rb;
    private Animator animator;
    private Damageable damageable;
    private Damageable damageableJugador;
    private Transform jugadorTransform;

    private SpriteRenderer spriteRenderer;
    private Material materialOriginal;
    private Coroutine rutinaDestello;

    private Attack ataque1;
    private Attack ataque2;
    private float empujeX1;
    private float empujeX2;
    private int ataquePreparado; // 0 = ninguno

    private Vector3 posicionInicial;
    private Vector3 escalaInicial;
    private LayerMask exclusionesOriginales;
    private int capaPlayer;
    private int capaEnemy;
    private int vidaMaxima;
    private int siguienteAtaque = 1;
    private bool enMovimiento;
    private bool cuerpoAtravesable;
    private bool derrotado;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        damageable = GetComponent<Damageable>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        materialOriginal = spriteRenderer.sharedMaterial;

        ataque1 = hitbox1.GetComponent<Attack>();
        ataque2 = hitbox2.GetComponent<Attack>();
        empujeX1 = Mathf.Abs(ataque1.knockback.x);
        empujeX2 = Mathf.Abs(ataque2.knockback.x);
        CancelarAtaque();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;

        posicionInicial = transform.position;
        escalaInicial = transform.localScale;
        exclusionesOriginales = colliderCuerpo.excludeLayers;
        capaPlayer = LayerMask.NameToLayer("Player");
        capaEnemy = LayerMask.NameToLayer("Enemy");
    }

    private void OnEnable()
    {
        damageable.damageableHit.AddListener(AlRecibirGolpe);
        damageable.damageableDeath.AddListener(AlMorirJefe);
    }

    private void OnDisable()
    {
        damageable.damageableHit.RemoveListener(AlRecibirGolpe);
        damageable.damageableDeath.RemoveListener(AlMorirJefe);
        animator.speed = 1f;
        CancelarAtaque();
        RestaurarMaterial();
    }

    private void Start()
    {
        // Damageable ya igualó health a maxHealth en Awake
        vidaMaxima = damageable.Health;
        MostrarBarra(false);
        SeguirJugador();
        StartCoroutine(RutinaCombate());
    }

    private void Update()
    {
        SeguirJugador();
    }

    private void OnDestroy()
    {
        if (damageableJugador != null)
            damageableJugador.damageableDeath.RemoveListener(AlMorirJugador);
    }

    private void FixedUpdate()
    {
        if (!derrotado)
            ActualizarSolidez();
    }

    // ---------- Jugador ----------

    private void SeguirJugador()
    {
        PlayerController jugador = PlayerController.instance;
        if (jugador == null) return;

        jugadorTransform = jugador.transform;

        Damageable actual = jugador.GetComponent<Damageable>();
        if (actual == damageableJugador) return;

        if (damageableJugador != null)
            damageableJugador.damageableDeath.RemoveListener(AlMorirJugador);

        damageableJugador = actual;
        damageableJugador.damageableDeath.AddListener(AlMorirJugador);
    }

    private bool JugadorDisponible()
    {
        return PlayerController.instance != null && PlayerController.instance.IsAlive;
    }

    // ---------- Combate ----------

    private IEnumerator RutinaCombate()
    {
        while (!JugadorDisponible() || zonaArena.detectedColliders.Count == 0)
            yield return null;

        MostrarBarra(true);

        while (!derrotado)
        {
            int ataque = siguienteAtaque;
            siguienteAtaque = OtroAtaque(ataque);

            yield return IrAAtacar(ataque);

            bool fase2 = EstaEnFase2();
            yield return EjecutarAtaque(ataque, fase2);

            if (fase2)
            {
                yield return new WaitForSeconds(pausaCombo);
                int segundo = OtroAtaque(ataque);

                // Si el jugador se alejó, vuelve a buscarlo
                if (JugadorFueraDeAlcance(segundo))
                    yield return IrAAtacar(segundo);

                yield return EjecutarAtaque(segundo, true);
            }

            // Ventana para que el jugador contraataque
            yield return new WaitForSeconds(fase2 ? vulnerableFase2 : tiempoVulnerable);
        }
    }

    private bool EstaEnFase2()
    {
        return damageable.Health <= vidaMaxima * umbralFase2;
    }

    private int OtroAtaque(int ataque)
    {
        return ataque == 1 ? 2 : 1;
    }

    private float DistanciaDe(int ataque)
    {
        return ataque == 1 ? distanciaAtaque1 : distanciaAtaque2;
    }

    private bool JugadorFueraDeAlcance(int ataque)
    {
        if (jugadorTransform == null) return false;

        float separacion = Mathf.Abs(jugadorTransform.position.x - rb.position.x);
        return separacion > DistanciaDe(ataque) + margenCombo;
    }

    private IEnumerator IrAAtacar(int ataque)
    {
        enMovimiento = true;
        ActualizarSolidez();
        animator.SetBool(AnimationStrings.isFlying, true);

        yield return Volar(rb.position + Vector2.up * alturaVuelo, velocidadVuelo);

        // Sigue el Transform del jugador mientras vuela
        float distancia = DistanciaDe(ataque);
        Vector2 destino = CalcularAterrizaje(distancia);
        float tiempo = 0f;

        while (tiempo < tiempoMaximoSeguimiento)
        {
            destino = CalcularAterrizaje(distancia);
            Vector2 sobre = destino + Vector2.up * alturaVuelo;

            if (Vector2.Distance(rb.position, sobre) <= 0.05f) break;

            MirarAlJugador();
            rb.MovePosition(Vector2.MoveTowards(
                rb.position, sobre, velocidadVuelo * Time.fixedDeltaTime));

            tiempo += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        // El destino queda fijo: el jugador ya puede esquivar
        yield return Volar(destino + Vector2.up * alturaVuelo, velocidadVuelo);
        MirarAlJugador();
        yield return new WaitForSeconds(pausaEnAire);
        yield return Volar(destino, velocidadVuelo * multiplicadorDescenso);

        animator.SetBool(AnimationStrings.isFlying, false);
        enMovimiento = false;
    }

    private IEnumerator Volar(Vector2 destino, float velocidad)
    {
        while (Vector2.Distance(rb.position, destino) > 0.05f)
        {
            MirarAlJugador();
            rb.MovePosition(Vector2.MoveTowards(
                rb.position, destino, velocidad * Time.fixedDeltaTime));
            yield return new WaitForFixedUpdate();
        }

        rb.MovePosition(destino);
        yield return new WaitForFixedUpdate();
    }

    private Vector2 CalcularAterrizaje(float distancia)
    {
        if (!JugadorDisponible() || jugadorTransform == null ||
            plataformas == null || plataformas.Length == 0)
            return rb.position;

        float jugadorX = jugadorTransform.position.x;
        Plataforma elegida = null;
        float menorSeparacion = float.MaxValue;

        foreach (Plataforma p in plataformas)
        {
            float min = Mathf.Min(p.limiteIzquierdo.position.x, p.limiteDerecho.position.x);
            float max = Mathf.Max(p.limiteIzquierdo.position.x, p.limiteDerecho.position.x);
            float separacion = Mathf.Abs(jugadorX - Mathf.Clamp(jugadorX, min, max));

            if (separacion < menorSeparacion)
            {
                menorSeparacion = separacion;
                elegida = p;
            }
        }

        Vector3 izq = elegida.limiteIzquierdo.position;
        Vector3 der = elegida.limiteDerecho.position;
        float minX = Mathf.Min(izq.x, der.x);
        float maxX = Mathf.Max(izq.x, der.x);

        // Posibles posiciones a cada lado, sin salir de la plataforma
        float a = Mathf.Clamp(jugadorX - distancia, minX, maxX);
        float b = Mathf.Clamp(jugadorX + distancia, minX, maxX);
        float separacionA = Mathf.Abs(a - jugadorX);
        float separacionB = Mathf.Abs(b - jugadorX);

        float x;
        if (Mathf.Abs(separacionA - separacionB) < 0.1f)
            x = Mathf.Abs(a - rb.position.x) < Mathf.Abs(b - rb.position.x) ? a : b;
        else
            x = separacionA > separacionB ? a : b;

        float y = Mathf.Lerp(izq.y, der.y, Mathf.InverseLerp(izq.x, der.x, x));
        return new Vector2(x, y);
    }

    private IEnumerator EjecutarAtaque(int numero, bool fase2)
    {
        // La dirección se bloquea al empezar el aviso
        MirarAlJugador();

        float aviso = numero == 1 ? avisoAtaque1 : avisoAtaque2;
        if (fase2) aviso *= multiplicadorAvisoFase2;
        yield return new WaitForSeconds(aviso);

        PrepararAtaque(numero);

        string trigger = numero == 1 ? AnimationStrings.attack1 : AnimationStrings.attack2;
        int estado = numero == 1 ? EstadoAtaque1 : EstadoAtaque2;
        animator.speed = velocidadAtaque;
        animator.SetTrigger(trigger);

        float limite = 1f;
        while (animator.GetCurrentAnimatorStateInfo(0).shortNameHash != estado && limite > 0f)
        {
            limite -= Time.deltaTime;
            yield return null;
        }

        if (limite <= 0f)
        {
            Debug.LogWarning("Cthulhu no entró en el ataque " + numero + ". Revisa el Animator.");
            animator.ResetTrigger(trigger);
        }

        while (true)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash != estado || info.normalizedTime >= 1f) break;
            yield return null;
        }

        animator.speed = 1f;
        CancelarAtaque();
    }

    private void MirarAlJugador()
    {
        if (jugadorTransform == null) return;

        float diferencia = jugadorTransform.position.x - transform.position.x;
        if (Mathf.Abs(diferencia) < 0.2f) return;

        bool jugadorALaIzquierda = diferencia < 0f;
        bool usarEscalaOriginal = jugadorALaIzquierda == spriteMiraIzquierda;

        Vector3 escala = escalaInicial;
        escala.x = usarEscalaOriginal ? escalaInicial.x : -escalaInicial.x;

        if (transform.localScale != escala)
            transform.localScale = escala;
    }

    // ---------- Hitboxes ----------

    private void PrepararAtaque(int numero)
    {
        CancelarAtaque();
        ataquePreparado = numero;

        float giro = Mathf.Sign(transform.localScale.x * escalaInicial.x);
        float direccion = giro * (spriteMiraIzquierda ? -1f : 1f);

        ataque1.knockback.x = empujeX1 * direccion;
        ataque2.knockback.x = empujeX2 * direccion;
    }

    // Animation Event de attack1Boss
    public void ActivarHitbox1()
    {
        if (ataquePreparado == 1)
            hitbox1.enabled = true;
    }

    // Animation Event de attack2Boss
    public void ActivarHitbox2()
    {
        if (ataquePreparado == 2)
            hitbox2.enabled = true;
    }

    // Animation Event de ambos ataques
    public void DesactivarHitboxes()
    {
        hitbox1.enabled = false;
        hitbox2.enabled = false;
    }

    private void CancelarAtaque()
    {
        ataquePreparado = 0;
        DesactivarHitboxes();
    }

    // ---------- Destello ----------

    private void AlRecibirGolpe(int dano, Vector2 knockback)
    {
        if (materialDestello == null) return;

        // Detiene solo el destello anterior, no el combate
        if (rutinaDestello != null)
            StopCoroutine(rutinaDestello);

        rutinaDestello = StartCoroutine(Destellar());
    }

    private IEnumerator Destellar()
    {
        spriteRenderer.sharedMaterial = materialDestello;
        yield return new WaitForSeconds(duracionDestello);
        spriteRenderer.sharedMaterial = materialOriginal;
        rutinaDestello = null;
    }

    private void RestaurarMaterial()
    {
        if (rutinaDestello != null)
        {
            StopCoroutine(rutinaDestello);
            rutinaDestello = null;
        }

        if (spriteRenderer != null)
            spriteRenderer.sharedMaterial = materialOriginal;
    }

    // ---------- Colisión del cuerpo ----------

    private void ActualizarSolidez()
    {
        bool haciendoDash = Physics2D.GetIgnoreLayerCollision(capaPlayer, capaEnemy);

        if (enMovimiento || haciendoDash)
        {
            if (!cuerpoAtravesable)
            {
                colliderCuerpo.excludeLayers = exclusionesOriginales.value | (1 << capaPlayer);
                cuerpoAtravesable = true;
            }
            return;
        }

        if (!cuerpoAtravesable) return;

        // No vuelve a ser sólido mientras el jugador esté encima o dentro
        if (PlayerController.instance != null)
        {
            Collider2D colJugador = PlayerController.instance.GetComponent<Collider2D>();

            if (colJugador != null)
            {
                ColliderDistance2D d = colliderCuerpo.Distance(colJugador);
                if (d.isValid && d.distance <= 0.05f) return;
            }
        }

        colliderCuerpo.excludeLayers = exclusionesOriginales;
        cuerpoAtravesable = false;
    }

    // ---------- Muerte y reinicio ----------

    private void DetenerTodo()
    {
        StopAllCoroutines();
        animator.speed = 1f;
        // Evita que el sprite se quede blanco al detener las corrutinas
        RestaurarMaterial();
        CancelarAtaque();
        animator.ResetTrigger(AnimationStrings.attack1);
        animator.ResetTrigger(AnimationStrings.attack2);
    }

    private void AlMorirJefe()
    {
        derrotado = true;
        DetenerTodo();
        animator.SetBool(AnimationStrings.isFlying, false);

        // Quieto, sin colisiones y sin recibir golpes
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        MostrarBarra(false);
    }

    private void AlMorirJugador()
    {
        if (derrotado) return;

        DetenerTodo();
        enMovimiento = true;
        StartCoroutine(ReiniciarTrasMuerte());
    }

    private IEnumerator ReiniciarTrasMuerte()
    {
        yield return new WaitForSeconds(esperaReinicio);

        while (!JugadorDisponible())
            yield return null;

        ReiniciarCombate();
    }

    // Público por si GameManagement necesita llamarlo
    public void ReiniciarCombate()
    {
        if (derrotado) return;

        DetenerTodo();

        rb.linearVelocity = Vector2.zero;
        rb.position = posicionInicial;
        transform.position = posicionInicial;
        transform.localScale = escalaInicial;

        animator.Rebind();
        animator.Update(0f);
        damageable.ResetHealth();

        siguienteAtaque = 1;

        // FixedUpdate le devolverá la solidez cuando no haya solapamiento
        enMovimiento = false;

        MostrarBarra(false);
        StartCoroutine(RutinaCombate());
    }

    private void MostrarBarra(bool visible)
    {
        if (barraJefe != null)
            barraJefe.SetActive(visible);
    }

    private void OnDrawGizmosSelected()
    {
        if (plataformas == null) return;

        Gizmos.color = Color.magenta;
        foreach (Plataforma p in plataformas)
        {
            if (p == null || p.limiteIzquierdo == null || p.limiteDerecho == null) continue;

            Gizmos.DrawLine(p.limiteIzquierdo.position, p.limiteDerecho.position);
            Gizmos.DrawSphere(p.limiteIzquierdo.position, 0.15f);
            Gizmos.DrawSphere(p.limiteDerecho.position, 0.15f);
        }
    }
}