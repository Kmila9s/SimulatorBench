-- Ejerce: jerarquia con componentes: ruta de datos de acumulador (registro B de operando, ALU y acumulador) con dos instancias de hi_reg8 y una de hi_alu8.
library ieee;
use ieee.std_logic_1164.all;

entity hi_acc_datapath is
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    load_b  : in  std_logic;
    load_a  : in  std_logic;
    op      : in  std_logic_vector(1 downto 0);
    data_in : in  std_logic_vector(7 downto 0);
    acc     : out std_logic_vector(7 downto 0);
    zero    : out std_logic
  );
end entity hi_acc_datapath;

architecture structural of hi_acc_datapath is
  component hi_reg8 is
    port (
      clk  : in  std_logic;
      rst  : in  std_logic;
      load : in  std_logic;
      d    : in  std_logic_vector(7 downto 0);
      q    : out std_logic_vector(7 downto 0)
    );
  end component hi_reg8;

  component hi_alu8 is
    port (
      a, b : in  std_logic_vector(7 downto 0);
      op   : in  std_logic_vector(1 downto 0);
      y    : out std_logic_vector(7 downto 0);
      zero : out std_logic
    );
  end component hi_alu8;

  signal a_q, b_q, alu_y : std_logic_vector(7 downto 0);
begin
  u_breg : hi_reg8
    port map (clk => clk, rst => rst, load => load_b, d => data_in, q => b_q);

  u_alu : hi_alu8
    port map (a => a_q, b => b_q, op => op, y => alu_y, zero => zero);

  u_areg : hi_reg8
    port map (clk => clk, rst => rst, load => load_a, d => alu_y, q => a_q);

  acc <= a_q;
end architecture structural;
