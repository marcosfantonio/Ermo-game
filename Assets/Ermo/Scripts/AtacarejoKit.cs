using UnityEngine;

namespace Ermo
{
    [CreateAssetMenu(fileName = "AtacarejoKit", menuName = "Ermo/Atacarejo Kit")]
    public sealed class AtacarejoKit : ScriptableObject
    {
        public GameObject piso, forro, luminaria, pilar, parede, portaCamara, portaSaida, portal, placaSetor, placaCorredor;
        public GameObject gondola, testeira, portaPalete, atendimento, ilha, freezer;
        public GameObject bandeja, palete, caixa, fardo, cartucho, garrafao, pacote;
        public GameObject luminariaMorta, placaSaida, seta, placa13, evaporador;
        public GameObject carrinho;
        // Cargas de palete já empilhadas (ver AtacarejoLayout.Cargo).
        public GameObject cargaCaixas, cargaCaixasG, cargaFardosPapel, cargaFardosLimpeza, cargaFardosAgua;
        public GameObject cargaLatasCola, cargaLatasLimao, cargaSacosArroz, cargaSacosAcucar, cargaGarrafoes;
        public GameObject fileiraLimpeza, fileiraHigiene, fileiraBebidas, fileiraMercearia;

        GameObject Cargo(int variant)
        {
            switch ((AtacarejoLayout.Cargo)variant)
            {
                case AtacarejoLayout.Cargo.CaixasGrandes: return cargaCaixasG;
                case AtacarejoLayout.Cargo.FardosPapel: return cargaFardosPapel;
                case AtacarejoLayout.Cargo.FardosLimpeza: return cargaFardosLimpeza;
                case AtacarejoLayout.Cargo.FardosAgua: return cargaFardosAgua;
                case AtacarejoLayout.Cargo.LatasCola: return cargaLatasCola;
                case AtacarejoLayout.Cargo.LatasLimao: return cargaLatasLimao;
                case AtacarejoLayout.Cargo.SacosArroz: return cargaSacosArroz;
                case AtacarejoLayout.Cargo.SacosAcucar: return cargaSacosAcucar;
                case AtacarejoLayout.Cargo.Garrafoes: return cargaGarrafoes;
                case AtacarejoLayout.Cargo.FileiraLimpeza: return fileiraLimpeza;
                case AtacarejoLayout.Cargo.FileiraHigiene: return fileiraHigiene;
                case AtacarejoLayout.Cargo.FileiraBebidas: return fileiraBebidas;
                case AtacarejoLayout.Cargo.FileiraMercearia: return fileiraMercearia;
                default: return cargaCaixas;
            }
        }

        public GameObject Prefab(AtacarejoLayout.Kind kind, int variant)
        {
            switch (kind)
            {
                case AtacarejoLayout.Kind.Piso: return piso;
                case AtacarejoLayout.Kind.Forro: return forro;
                case AtacarejoLayout.Kind.Luminaria: return luminaria;
                case AtacarejoLayout.Kind.LuminariaAcesa: return luminaria;
                case AtacarejoLayout.Kind.Pilar: return pilar;
                case AtacarejoLayout.Kind.Gondola: return gondola;
                case AtacarejoLayout.Kind.Bandeja: return bandeja;
                case AtacarejoLayout.Kind.Testeira: return testeira;
                case AtacarejoLayout.Kind.Palete: return palete;
                case AtacarejoLayout.Kind.Caixa: return caixa;
                case AtacarejoLayout.Kind.PortaPalete: return portaPalete;
                case AtacarejoLayout.Kind.Ilha: return ilha;
                case AtacarejoLayout.Kind.Freezer: return freezer;
                case AtacarejoLayout.Kind.Portal: return portal;
                case AtacarejoLayout.Kind.CaixaAtendimento: return atendimento;
                case AtacarejoLayout.Kind.Parede: return parede;
                case AtacarejoLayout.Kind.PortaCamara: return portaCamara;
                case AtacarejoLayout.Kind.PortaFrigorifico: return portaCamara;
                case AtacarejoLayout.Kind.PortaFundo: return portaSaida;
                case AtacarejoLayout.Kind.PlacaSetor: return placaSetor;
                case AtacarejoLayout.Kind.PlacaCorredor: return placaCorredor;
                case AtacarejoLayout.Kind.PortaSaida: return portaSaida;
                case AtacarejoLayout.Kind.LuminariaMorta: return luminariaMorta;
                case AtacarejoLayout.Kind.PlacaSaida: return placaSaida;
                case AtacarejoLayout.Kind.Seta: return seta;
                case AtacarejoLayout.Kind.Placa13: return placa13;
                case AtacarejoLayout.Kind.Evaporador: return evaporador;
                case AtacarejoLayout.Kind.Carga: return Cargo(variant);
                default:
                    switch (variant & 3)
                    {
                        case 1: return cartucho;
                        case 2: return garrafao;
                        case 3: return pacote;
                        default: return fardo;
                    }
            }
        }
    }
}
